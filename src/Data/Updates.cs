using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace WeatherWidget
{
    // Новая версия на GitHub: раз в сутки (и по пункту меню) виджет смотрит последний релиз
    // (https://api.github.com/repos/<владелец>/<репозиторий>/releases/latest) и, если он новее,
    // показывает в меню «Обновить до версии …». Обновление — только по нажатию: скачать архив релиза,
    // проверить подпись (файл .sig рядом с архивом, tools\sign-release.ps1) и версию exe, подменить exe и перезапуститься.
    sealed class UpdateInfo
    {
        public string Version;   // «1.2.0»
        public string Url;       // страница релиза
        public string ZipUrl;    // WeatherWidget-<версия>.zip; null — в релизе нет архива
        public string SigUrl;    // WeatherWidget-<версия>.zip.sig; null — релиз не подписан

        // обновиться прямо из виджета можно, только если есть и архив, и его подпись
        public bool CanInstall { get { return ZipUrl != null && SigUrl != null; } }
    }

    static class Updates
    {
        // «владелец/репозиторий» на GitHub; пусто — проверка выключена
        public static readonly string Repo = "STANFORDVIBE/WeatherWidget";
        public const string ExeName = "WeatherWidget.exe";

        // Открытая часть ключа, которым подписываются релизы (закрытая — только у автора, tools\sign-release.ps1).
        // Подделать подпись, не имея закрытого ключа, нельзя — даже получив доступ к GitHub.
        public const string PublicKey = "<RSAKeyValue><Modulus>2N0d54VnTIaCjzk0wf4Qlu6oeMJiXbZvoEeSnwDT11dEvQ9ThawiCY9ZLKOobZbTlnl6kufw9bL9rPQiTI1VHmEP2KIdnMkMVT01cpbqCP64vim331KdW/bxIFzHeg7cCXNR/na8MaftTm1pw+iPyydFOvqlLvRk5+GxJv6RdvzNzRzpr/rK/fs9iS45/kIewiSyVXi1OejMeFfy/dK2taHbBc9Ld3pRCS2vWK7pkUjXFFZ6lpLRLFklJ//eZ+z2ZExOEGDosdLcqrplbQSFQgUIER51EOnZknHkv6vyp+3Vh4G9EGCOeZTEAOnY2HDJ8hgx4FWnPHjfksTq0ipcFeC8zOnOZkmMm0ts6IUAp9mU94jUou9qXfduxgVXpw0v6gJOIVHb5qtt+X3h5toQ4n+BKdlrPJisDHXTwA3YE5VYE4MODxdhbPAqbbcmwjsaoi6kIHWiyGgl2AAY8g+SqsklCrGwaTjkrkWL/f9Wc93F63pQVko0PvL6BzPq9JYB</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        public static string LatestUrl(string repo)
        {
            return "https://api.github.com/repos/" + repo + "/releases/latest";
        }

        // Последний релиз, если он новее current; иначе null
        public static UpdateInfo Newer(string json, string current)
        {
            Dictionary<string, object> r = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            object tag, url, assets;
            if (!r.TryGetValue("tag_name", out tag) || tag == null) return null;
            string v = tag.ToString().TrimStart('v', 'V');
            Version latest, mine;
            if (!System.Version.TryParse(v, out latest) || !System.Version.TryParse(current, out mine) || latest <= mine) return null;
            UpdateInfo u = new UpdateInfo();
            u.Version = v;
            u.Url = r.TryGetValue("html_url", out url) && url != null ? url.ToString() : "https://github.com/" + Repo + "/releases/latest";
            if (r.TryGetValue("assets", out assets) && assets is object[])
            {
                string zip = "WeatherWidget-" + v + ".zip";
                foreach (object o in (object[])assets)
                {
                    Dictionary<string, object> a = o as Dictionary<string, object>;
                    object name, link;
                    if (a == null || !a.TryGetValue("name", out name) || !a.TryGetValue("browser_download_url", out link) || link == null) continue;
                    if (zip.Equals(name as string, StringComparison.OrdinalIgnoreCase)) u.ZipUrl = link.ToString();
                    else if ((zip + ".sig").Equals(name as string, StringComparison.OrdinalIgnoreCase)) u.SigUrl = link.ToString();
                }
            }
            return u;
        }

        // Не бросает исключений: нет связи или репозиторий не задан — null
        public static UpdateInfo Check(Func<string, string> download)
        {
            if (Repo == "") return null;
            try { return Newer(download(LatestUrl(Repo)), Program.Version); }
            catch { return null; }
        }

        // ---------- Установка ----------

        // exe из архива релиза, если подпись архива (файл .sig: RSA + SHA-256 в base64) сходится с ключом publicKeyXml
        public static byte[] ExtractExe(byte[] zip, string sigText, string publicKeyXml)
        {
            byte[] sig;
            try { sig = Convert.FromBase64String((sigText ?? "").Trim()); }
            catch (FormatException) { sig = new byte[0]; }
            bool ok;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(publicKeyXml);
                ok = sig.Length > 0 && rsa.VerifyData(zip, "SHA256", sig);
            }
            if (!ok) throw new InvalidDataException("подпись архива не сходится — обновление могло быть подменено");

            using (ZipArchive a = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                foreach (ZipArchiveEntry e in a.Entries)
                    if (e.Name.Equals(ExeName, StringComparison.OrdinalIgnoreCase))
                        using (Stream s = e.Open())
                        using (MemoryStream m = new MemoryStream())
                        {
                            s.CopyTo(m);
                            return m.ToArray();
                        }
            throw new InvalidDataException("в архиве нет " + ExeName);
        }

        // Подменить exe новой версией. Запущенный exe нельзя перезаписать, но можно переименовать:
        // старый уходит в WeatherWidget.old.exe (удаляется при следующем запуске), новый встаёт на его место.
        // Сначала новый файл проверяется: это сборка виджета ровно той версии, что обещал релиз.
        public static void Install(string exePath, byte[] newExe, string version)
        {
            string fresh = exePath + ".new", old = OldPath(exePath);
            File.WriteAllBytes(fresh, newExe);
            try
            {
                AssemblyName n = AssemblyName.GetAssemblyName(fresh);
                Version want = System.Version.Parse(version);
                if (n.Name != "WeatherWidget" || n.Version == null || n.Version.Major != want.Major || n.Version.Minor != want.Minor ||
                    n.Version.Build != Math.Max(0, want.Build))
                    throw new InvalidDataException("в архиве не та версия программы");
                if (File.Exists(old)) File.Delete(old);
                File.Move(exePath, old);
                try { File.Move(fresh, exePath); }
                catch { File.Move(old, exePath); throw; }   // вернуть как было
            }
            finally
            {
                try { if (File.Exists(fresh)) File.Delete(fresh); } catch { }
            }
        }

        public static string OldPath(string exePath) { return Path.ChangeExtension(exePath, ".old.exe"); }

        // После обновления: удалить прежний exe (раньше нельзя — он ещё работал)
        public static void CleanUp(string exePath)
        {
            try { string old = OldPath(exePath); if (File.Exists(old)) File.Delete(old); } catch { }
        }
    }
}
