using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace WeatherWidget.Tests
{
    // Автотесты логики виджета. Без внешних библиотек: каждый тест — метод,
    // проверки через Check/Eq, итог и код возврата — в Main (0 — всё прошло).
    static class Program
    {
        static int passed, failed;
        static string fixtures;

        // тестовые города (предустановленных городов в виджете нет)
        static readonly City Moscow = new City("Москва", "Россия", 55.7558, 37.6173);
        static readonly City Spb = new City("Санкт-Петербург", "Россия", 59.9343, 30.3351);
        static readonly City Omsk = new City("Омск", "Россия", 54.9885, 73.3242);

        [STAThread]
        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            L.Use("ru");   // тесты пишутся по-русски, английский проверяется отдельно
            Units.Use("metric");   // °C и м/с; °F и mph — в отдельном тесте
            fixtures = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\tests\fixtures"));

            Run("Коды погоды", WeatherCodesMap);
            Run("Формат температуры", DegFormat);
            Run("Ветер и влажность простыми словами", Feelings);
            Run("Совет по одежде", ClothesAdvice);
            Run("Разбор прогноза Open-Meteo", ParseForecast);
            Run("Прогноз без блока daily", ParseForecastWithoutDaily);
            Run("Пустое поле в ответе Open-Meteo", ParseForecastNullField);
            Run("Прошедшие дни прогноза не показываются", UpcomingDays);
            Run("Осадки по почасовому прогнозу", PrecipAdvice);
            Run("Разбор поиска города", ParseSearch);
            Run("Списки городов", CityLists);
            Run("Свои города", CustomCitiesList);
            Run("Порядок «динамической погоды»", Rotation);
            Run("Настройки: сохранение и загрузка", SettingsRoundTrip);
            Run("Настройки: старый формат файла", SettingsLegacy);
            Run("Настройки: повреждённый и отсутствующий файл", SettingsBroken);
            Run("MET Norway: коды погоды", MetNoSymbols);
            Run("MET Norway: ощущаемая температура и часовой пояс", MetNoFormulas);
            Run("MET Norway: разбор прогноза", MetNoParse);
            Run("Кэш погоды", Cache);
            Run("Цепочка источников: Open-Meteo → MET Norway → кэш", ServiceFallback);
            Run("Основной адрес Open-Meteo заблокирован — запасной", OpenMeteoMirror);
            Run("Медленная сеть: источники наперегонки", SlowNetwork);
            Run("Опоздавший ответ Open-Meteo подставляется", LateAnswer);
            Run("Сбои источников — в журнал", SourceFailures);
            Run("Давность данных и приписка к подсказке", AgeAndNotes);
            Run("Окно: размер при запуске с разным масштабом", WindowSizeOnStart);
            Run("Первый запуск: город не выбран", FirstStart);
            Run("Панель выбора города", Picker);
            Run("Подсказка в стиле виджета", Tooltip);
            Run("Прозрачность фона", Transparency);
            Run("Английский язык", English);
            Run("Названия своих городов при смене языка", CityNamesTranslate);
            Run("Подсказки при опечатках в поиске города", Typos);
            Run("Единицы: °F и mph", ImperialUnits);
            Run("Проверка обновлений", UpdateCheck);
            Run("Час прогноза Open-Meteo — погода за следующий час", OpenMeteoHourShift);
            Run("Восход, закат и УФ-индекс", SunAndUv);
            Run("Установка обновления", UpdateInstall);
            Run("Журнал ошибок", ErrorLogFile);
            Run("Окно: масштаб сохраняется без масштаба экрана", ScaleSaved);
            Run("Поиск города: сервер и подсказки", CitySearchFind);
            Run("Расписание обновлений погоды", Schedule);
            Run("Обновление программы из меню", Updater);
            Run("Окно освобождает таймеры и подписки", FormDisposesSchedule);

            Console.WriteLine();
            Console.WriteLine(failed == 0 ? "ВСЕ ТЕСТЫ ПРОШЛИ: " + passed + " проверок" : "ОШИБКИ: " + failed + " из " + (passed + failed));
            return failed == 0 ? 0 : 1;
        }

        // ---------- мини-фреймворк ----------

        static void Run(string name, Action test)
        {
            int before = failed;
            try { test(); }
            catch (Exception e) { Fail("исключение: " + e.GetType().Name + ": " + e.Message); }
            Console.WriteLine((failed == before ? "  OK    " : "  FAIL  ") + name);
        }

        static void Check(bool cond, string what)
        {
            if (cond) passed++; else Fail(what);
        }

        static void Eq<T>(T expected, T actual, string what)
        {
            if (Equals(expected, actual)) passed++;
            else Fail(what + ": ожидалось «" + expected + "», получено «" + actual + "»");
        }

        static void Fail(string what)
        {
            failed++;
            Console.WriteLine("        ✗ " + what);
        }

        static string Fixture(string name) { return File.ReadAllText(Path.Combine(fixtures, name), Encoding.UTF8); }

        static string TempFile()
        {
            return Path.Combine(Path.GetTempPath(), "WeatherWidget.Tests", Guid.NewGuid().ToString("N"), "settings.txt");
        }

        // ---------- тесты ----------

        // Случай из Омска: морось была в 21–22 и 22–23, дальше сухо. В ответе Open-Meteo погода у часа T —
        // за T−1…T, а виджет понимает час T как T…T+1. Раньше полоска и совет опаздывали на час.
        static void OpenMeteoHourShift()
        {
            string json = "{\"utc_offset_seconds\":21600," +
                "\"current\":{\"time\":\"2026-10-29T22:15\",\"temperature_2m\":3.9,\"apparent_temperature\":-0.8,\"relative_humidity_2m\":95," +
                "\"weather_code\":3,\"wind_speed_10m\":5.8,\"is_day\":0}," +
                "\"hourly\":{\"time\":[\"2026-10-29T22:00\",\"2026-10-29T23:00\",\"2026-10-30T00:00\",\"2026-10-30T01:00\"]," +
                "\"temperature_2m\":[3.9,3.5,3.1,2.6],\"weather_code\":[51,51,3,3],\"precipitation_probability\":[100,94,78,53],\"is_day\":[0,0,0,0]}}";
            WeatherData d = OpenMeteo.ParseForecast(new City("Омск", "Россия", 54.9885, 73.3242), json);
            Eq(3, d.Hours.Count, "у последнего часа ряда нет погоды на час вперёд");
            Eq(51, d.Hours[0].Code, "22:00–23:00 — морось (из записи 23:00)");
            Eq(94, d.Hours[0].Precip, "вероятность — тоже из записи 23:00");
            Eq(3.9, d.Hours[0].Temp, "температура — на 22:00");
            Eq(3, d.Hours[1].Code, "23:00–00:00 — уже сухо");
            DateTime now = new DateTime(2026, 10, 29, 16, 15, 0, DateTimeKind.Utc);   // 22:15 в Омске
            Eq("Скоро морось (94%) — возьмите зонт.", Advice.PrecipNote(d, now), "морось в текущем часе");
        }

        static void SunAndUv()
        {
            WeatherData d = OpenMeteo.ParseForecast(Moscow, Fixture("forecast.json"));   // сейчас 25 октября 18:30 МСК
            Eq(4, d.Sun.Count, "восход и закат на 4 дня, с сегодняшнего");
            Eq(new DateTime(2026, 10, 25, 4, 21, 0, DateTimeKind.Utc), d.Sun[0].RiseUtc, "восход в UTC");
            Eq(-1.0, d.Sun[2].Uv, "пустой УФ-индекс — неизвестен");

            DateTime evening = new DateTime(2026, 10, 25, 15, 30, 0, DateTimeKind.Utc);
            Eq("\n\nЗавтра восход 07:23, закат 17:02.", Advice.SunNote(d, evening), "после заката — завтрашние");
            DateTime morning = new DateTime(2026, 10, 26, 6, 0, 0, DateTimeKind.Utc);
            Eq("\n\nВосход 07:23, закат 17:02.\nУФ-индекс до 4 — днём пригодится крем от солнца.", Advice.SunNote(d, morning), "днём — сегодняшние и УФ");
            Eq("\n\nВосход 07:21, закат 17:04.", Advice.SunNote(d, new DateTime(2026, 10, 25, 3, 0, 0, DateTimeKind.Utc)), "низкий УФ не упоминается");
            Eq("", Advice.SunNote(d, new DateTime(2026, 11, 5, 9, 0, 0, DateTimeKind.Utc)), "старые данные — ничего");
            Eq("", Advice.SunNote(new WeatherData(), morning), "MET Norway — ничего");

            // шкала УФ и полярные день и ночь
            SunDay s = new SunDay();
            s.Date = new DateTime(2026, 10, 26);
            s.RiseUtc = new DateTime(2026, 10, 26, 3, 0, 0, DateTimeKind.Utc);
            s.SetUtc = new DateTime(2026, 10, 26, 15, 0, 0, DateTimeKind.Utc);
            WeatherData u = new WeatherData();
            u.Sun.Add(s);
            DateTime noon = new DateTime(2026, 10, 26, 9, 0, 0, DateTimeKind.Utc);
            s.Uv = 6.6;
            Check(Advice.SunNote(u, noon).EndsWith("УФ-индекс до 7 (высокий) — нужны крем от солнца и головной убор."), "УФ 7 — высокий");
            s.Uv = 9;
            Check(Advice.SunNote(u, noon).Contains("(очень высокий)"), "УФ 9 — очень высокий");
            s.Uv = 11.4;
            Check(Advice.SunNote(u, noon).Contains("(экстремальный)"), "УФ 11 — экстремальный");
            s.SetUtc = s.RiseUtc;
            Eq("\n\nПолярная ночь — солнце сегодня не встаёт.", Advice.SunNote(u, noon), "полярная ночь");
            s.SetUtc = s.RiseUtc.AddHours(24);
            s.Uv = 2;
            Eq("\n\nПолярный день — солнце сегодня не заходит.", Advice.SunNote(u, noon), "полярный день");

            L.Use("en");
            try { Eq("\n\nTomorrow: sunrise 07:23, sunset 17:02.", Advice.SunNote(d, evening), "по-английски"); }
            finally { L.Use("ru"); }

            // кэш сохраняет восход, закат и УФ
            string dir = Path.GetDirectoryName(TempFile());
            WeatherCache cache = new WeatherCache(dir);
            d.FetchedUtc = DateTime.UtcNow;
            cache.Save(d);
            WeatherData c = cache.Load(Moscow, TimeSpan.FromHours(1));
            Check(c != null && c.Sun.Count == 4, "кэш: 4 дня");
            Eq(Advice.SunNote(d, morning), Advice.SunNote(c, morning), "кэш: та же подсказка");
            Directory.Delete(dir, true);
        }

        static void ErrorLogFile()
        {
            string path = Path.Combine(Path.GetDirectoryName(TempFile()), "error.log");
            DateTime now = new DateTime(2026, 10, 29, 18, 30, 0);
            ErrorLog.Reset();
            ErrorLog.Write(path, new InvalidOperationException("сломалась отрисовка"), now);
            string text = File.ReadAllText(path);
            Check(text.StartsWith("2026-10-29 18:30:00  WeatherWidget " + WeatherWidget.Program.Version), "время и версия");
            Check(text.Contains("сломалась отрисовка"), "текст ошибки");

            // та же ошибка в каждом кадре не раздувает журнал
            long len = new FileInfo(path).Length;
            ErrorLog.Write(path, new InvalidOperationException("сломалась отрисовка"), now);
            Eq(len, new FileInfo(path).Length, "повтор подряд не пишется");
            ErrorLog.Write(path, new ArgumentException("другая"), now);
            Check(new FileInfo(path).Length > len, "другая ошибка пишется");
            ErrorLog.Write(path, null, now);   // не падает

            // короткая запись — одной строкой, без стека
            len = new FileInfo(path).Length;
            ErrorLog.Note(path, "Open-Meteo, Омск: WebException: (429) Too Many Requests", now);
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            Eq("2026-10-29 18:30:00  Open-Meteo, Омск: WebException: (429) Too Many Requests", lines[lines.Length - 1], "запись одной строкой");
            len = new FileInfo(path).Length;
            ErrorLog.Note(path, "Open-Meteo, Омск: WebException: (429) Too Many Requests", now);
            Eq(len, new FileInfo(path).Length, "та же запись подряд не повторяется");
            ErrorLog.Note(path, "", now);   // пустая не пишется и не падает
            Eq(len, new FileInfo(path).Length, "пустая запись");

            // большой журнал начинается заново, прошлый — в error.old.log
            File.WriteAllText(path, new string('x', (int)ErrorLog.MaxBytes + 10));
            ErrorLog.Write(path, new Exception("после переполнения"), now);
            string old = Path.Combine(Path.GetDirectoryName(path), "error.old.log");
            Check(File.Exists(old) && new FileInfo(old).Length > ErrorLog.MaxBytes, "прошлый журнал сохранён");
            Check(new FileInfo(path).Length < 10000 && File.ReadAllText(path).Contains("после переполнения"), "новый журнал");

            ErrorLog.Reset();
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        // В настройки пишется масштаб, выбранный пользователем; у тестов (без манифеста) масштаб экрана — 1
        static void ScaleSaved()
        {
            string path = TempFile();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "city=Омск\ncountry=Россия\nlat=54.9885\nlon=73.3242\nscale=1.5\n");
            using (WeatherForm f = new WeatherForm(path)) f.SaveSettings();
            Settings l = Settings.Load(path);
            Check(l.Scale.HasValue && Math.Abs(l.Scale.Value - 1.5f) < 0.01, "масштаб 1.5 сохранился");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        static void WeatherCodesMap()
        {
            Eq(Sky.Sunny, WeatherCodes.ToSky(0), "0 — ясно");
            Eq(Sky.Sunny, WeatherCodes.ToSky(1), "1 — преимущественно ясно");
            Eq(Sky.PartlyCloudy, WeatherCodes.ToSky(2), "2 — переменная облачность");
            Eq(Sky.Cloudy, WeatherCodes.ToSky(3), "3 — пасмурно");
            Eq(Sky.Cloudy, WeatherCodes.ToSky(45), "45 — туман");
            Eq(Sky.Rain, WeatherCodes.ToSky(53), "53 — морось");
            Eq(Sky.Rain, WeatherCodes.ToSky(63), "63 — дождь");
            Eq(Sky.Snow, WeatherCodes.ToSky(73), "73 — снег");
            Eq(Sky.Snow, WeatherCodes.ToSky(86), "86 — снегопад");
            Eq(Sky.Rain, WeatherCodes.ToSky(95), "95 — гроза");
            Eq("Пасмурно", WeatherCodes.Describe(3), "описание 3");
            Eq("Снегопад", WeatherCodes.Describe(85), "описание 85");
            Eq("Гроза", WeatherCodes.Describe(99), "описание 99");
        }

        static void DegFormat()
        {
            Eq("0°", Format.Deg(0.4), "0.4");
            Eq("0°", Format.Deg(-0.4), "-0.4 — без «-0»");
            Eq("+1°", Format.Deg(0.5), "0.5 округляется вверх");
            Eq("-3°", Format.Deg(-2.5), "-2.5 округляется от нуля");
            Eq("+12°", Format.Deg(12.49), "12.49");
        }

        static void Feelings()
        {
            Eq("штиль, ветра нет", Advice.WindFeel(0), "ветер 0");
            Eq("лёгкий ветерок, почти не чувствуется", Advice.WindFeel(1.9), "ветер 1.9");
            Eq("слабый ветер, шевелит листья", Advice.WindFeel(2), "ветер 2 — граница");
            Eq("штормовой, лучше переждать дома", Advice.WindFeel(15), "ветер 15");
            Eq("сухой воздух, сушит кожу и губы", Advice.HumidityFeel(25, 0), "влажность 25%");
            Eq("комфортно", Advice.HumidityFeel(58, 18), "влажность 58%");
            Eq("сыро и промозгло, холод пробирает", Advice.HumidityFeel(85, 2), "85% в холод");
            Eq("очень влажно, душно и липко", Advice.HumidityFeel(82, 27), "82% в жару");
        }

        static void ClothesAdvice()
        {
            WeatherData d = new WeatherData();
            d.Feels = 19; d.Sky = Sky.Sunny; d.Wind = 2;
            Check(Advice.Clothes(d).StartsWith("Тепло — можно в футболке"), "+19 — футболка");
            d.Feels = 14;
            Check(Advice.Clothes(d).Contains("худи"), "+14 — худи");
            d.Feels = 2; d.Sky = Sky.Rain;
            string s = Advice.Clothes(d);
            Check(s.Contains("тёплая куртка") && s.Contains("зонт"), "+2 и дождь — куртка и зонт");
            d.Feels = -20; d.Sky = Sky.Snow; d.Wind = 10;
            s = Advice.Clothes(d);
            Check(s.Contains("пуховик") && s.Contains("обувь") && s.Contains("Сильный ветер"), "-20, снег, ветер");
            d.Humidity = 85;
            Check(Advice.TipText(d).StartsWith("Ощущается как -20°C\nВетер 10 м/с"), "текст подсказки");
        }

        static void ParseForecast()
        {
            City moscow = Moscow;
            WeatherData d = OpenMeteo.ParseForecast(moscow, Fixture("forecast.json"));
            Check(ReferenceEquals(moscow, d.City), "город сохраняется");
            Eq(7.4, d.Temp, "температура");
            Eq(3.9, d.Feels, "ощущается");
            Eq(4.2, d.Wind, "ветер");
            Eq(81, d.Humidity, "влажность");
            Eq(61, d.Code, "код погоды");
            Eq(Sky.Rain, d.Sky, "тип неба");
            Eq(false, d.IsDay, "ночь");
            Eq(10800, d.UtcOffset, "часовой пояс");
            // сегодня пропускается, день с null — тоже: остаются 26 (Пн) и 28 (Ср)
            Eq(2, d.Days.Count, "дней в прогнозе");
            if (d.Days.Count == 2)
            {
                Eq("Пн, 26", d.Days[0].Label, "подпись дня 1");
                Eq(Sky.Cloudy, d.Days[0].Sky, "небо дня 1");
                Eq(8.0, d.Days[0].Max, "максимум дня 1");
                Eq("Ср, 28", d.Days[1].Label, "подпись дня 2");
                Eq(Sky.Snow, d.Days[1].Sky, "небо дня 2");
                Eq(-2.4, d.Days[1].Min, "минимум дня 2");
                Eq(new DateTime(2026, 10, 26), d.Days[0].Date, "дата дня 1");
            }

            // по часам: с текущего часа (18:00 местного) на сутки, час с null пропущен
            Eq(23, d.Hours.Count, "часов в прогнозе");
            if (d.Hours.Count == 23)
            {
                HourForecast h = d.Hours[0];
                Eq(new DateTime(2026, 10, 25, 15, 0, 0, DateTimeKind.Utc), h.Utc, "первый час — 18:00 МСК в UTC");
                Eq(DateTimeKind.Utc, h.Utc.Kind, "время часа — UTC");
                Eq(61, h.Code, "код часа");
                Eq(Sky.Rain, h.Sky, "небо часа");
                Eq(70, h.Precip, "вероятность осадков");
                Eq(false, h.IsDay, "ночь");
                Eq(3.4, h.Temp, "температура часа");
                Check(!d.Hours.Exists(x => x.Utc == new DateTime(2026, 10, 26, 3, 0, 0)), "час без температуры пропущен");
                // погода и вероятность у часа T в ответе — за T−1…T, поэтому пустая вероятность у 09:00 МСК
                // относится к часу 08:00–09:00 (05:00 UTC)
                HourForecast noProb = d.Hours.Find(x => x.Utc == new DateTime(2026, 10, 26, 5, 0, 0));
                Eq(-1, noProb != null ? noProb.Precip : -99, "вероятность null — неизвестна");
            }
        }

        static void ParseForecastNullField()
        {
            string json = Fixture("forecast.json").Replace("\"temperature_2m\":7.4", "\"temperature_2m\":null");
            bool threw = false;
            try { OpenMeteo.ParseForecast(Moscow, json); }
            catch (FormatException) { threw = true; }
            Check(threw, "пустая температура — ошибка ответа (дальше запасной источник), а не «0°»");
        }

        static void UpcomingDays()
        {
            WeatherData d = OpenMeteo.ParseForecast(Moscow, Fixture("forecast.json"));   // дни 26 и 28 октября, МСК
            Eq(2, d.UpcomingDays(new DateTime(2026, 10, 25, 15, 30, 0, DateTimeKind.Utc), 3).Count, "25-го видны оба дня");
            List<DayForecast> later = d.UpcomingDays(new DateTime(2026, 10, 26, 22, 0, 0, DateTimeKind.Utc), 3);
            Eq(1, later.Count, "в 01:00 27-го по Москве — только 28-е");
            if (later.Count == 1) Eq("Ср, 28", later[0].Label, "оставшийся день");
            Eq(0, d.UpcomingDays(new DateTime(2026, 10, 28, 21, 30, 0, DateTimeKind.Utc), 3).Count, "все дни прошли");
            Eq(1, d.UpcomingDays(new DateTime(2026, 10, 25, 15, 30, 0, DateTimeKind.Utc), 1).Count, "не больше max");
            d.Days.Add(new DayForecast { Label = "Чт, 29" });
            Eq(1, d.UpcomingDays(new DateTime(2026, 10, 28, 21, 30, 0, DateTimeKind.Utc), 3).Count, "день без даты (старый кэш) показывается");
        }

        // Погода с почасовым прогнозом: МСК, сейчас 18:30 (15:30 UTC), часы с 18:00 местного
        static readonly DateTime Now1830 = new DateTime(2026, 10, 25, 15, 30, 0, DateTimeKind.Utc);

        static WeatherData WithHours(Sky now, int hours, params int[] wet)   // wet: номер часа, код, вероятность, …
        {
            WeatherData d = new WeatherData();
            d.Feels = 10;
            d.Sky = now;
            d.UtcOffset = 10800;
            for (int i = 0; i < hours; i++)
            {
                HourForecast h = new HourForecast();
                h.Utc = new DateTime(2026, 10, 25, 15, 0, 0, DateTimeKind.Utc).AddHours(i);
                h.Code = 2;
                h.Precip = 10;
                for (int k = 0; k + 2 < wet.Length; k += 3)
                    if (wet[k] == i) { h.Code = wet[k + 1]; h.Precip = wet[k + 2]; }
                h.Sky = WeatherCodes.ToSky(h.Code);
                d.Hours.Add(h);
            }
            return d;
        }

        static void PrecipAdvice()
        {
            Eq("С 21:00 дождь (80%) — возьмите зонт.", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 3, 61, 80), Now1830), "сухо, дождь через 3 часа");
            WeatherData unlikely = WithHours(Sky.Cloudy, 16, 3, 61, 30);
            Eq("", Advice.PrecipNote(unlikely, Now1830), "дождь с вероятностью 30% — не пугаем");
            Check(!Advice.Clothes(unlikely, Now1830).Contains("зонт"), "и в совете по одежде зонта нет");
            Eq("С 21:00 снег (60%).", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 3, 73, 60), Now1830), "снег — без зонта");
            Eq("С 21:00 ливень — возьмите зонт.", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 3, 80, -1), Now1830), "вероятность неизвестна (MET Norway)");
            Eq("Скоро дождь (70%) — возьмите зонт.", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 0, 61, 70), Now1830), "дождь уже в текущем часе");
            Eq("", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 13, 61, 90), Now1830), "дальше 12 часов не смотрим");
            Eq("Возьмите зонт — дождь до 20:00.", Advice.PrecipNote(WithHours(Sky.Rain, 16, 0, 61, 90, 1, 61, 90), Now1830), "идёт дождь — до какого часа");
            Eq("Возьмите зонт или дождевик.", Advice.PrecipNote(WithHours(Sky.Rain, 16, 0, 61, 90, 1, 61, 90, 2, 61, 90, 3, 61, 90, 4, 61, 90,
                5, 61, 90, 6, 61, 90, 7, 61, 90, 8, 61, 90, 9, 61, 90, 10, 61, 90, 11, 61, 90, 12, 61, 90), Now1830), "дождь не кончится");
            Eq("Непромокаемая обувь не помешает.", Advice.PrecipNote(WithHours(Sky.Snow, 16), Now1830), "идёт снег");

            // прогноз устарел (кэш двухдневной давности) — только по текущему небу
            DateTime later = Now1830.AddDays(2);
            Eq("Возьмите зонт или дождевик.", Advice.PrecipNote(WithHours(Sky.Rain, 16, 0, 61, 90), later), "старый прогноз, идёт дождь");
            Eq("", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 3, 61, 90), later), "старый прогноз не пугает дождём");

            WeatherData real = OpenMeteo.ParseForecast(Moscow, Fixture("forecast.json"));
            // в ответе дождь у 18:00 и 19:00 (то есть за 17–18 и 18–19), у 20:00 — пасмурно (за 19–20)
            Eq("Возьмите зонт — дождь до 19:00.", Advice.PrecipNote(real, Now1830), "по ответу Open-Meteo");
        }

        static void ParseForecastWithoutDaily()
        {
            WeatherData d = OpenMeteo.ParseForecast(Cities.World[0], Fixture("forecast-no-daily.json"));
            Eq(18.6, d.Temp, "температура");
            Eq(true, d.IsDay, "день");
            Eq(-25200, d.UtcOffset, "часовой пояс −7");
            Eq(0, d.Days.Count, "без прогноза — пустой список, а не ошибка");
        }

        static void ParseSearch()
        {
            List<GeoResult> r = OpenMeteo.ParseSearch(Fixture("search.json"));
            Eq(2, r.Count, "результат без координат пропущен");
            if (r.Count == 2)
            {
                Eq("Берлин, Германия", r[0].Label, "регион совпадает с названием — не повторяется");
                Eq("Берлин, Нью-Гэмпшир, США", r[1].Label, "одноимённый город — с регионом");
                Eq("США", r[1].City.Country, "страна");
                Check(Math.Abs(r[1].City.Lon + 71.18508) < 1e-9, "долгота");
            }
            Eq(0, OpenMeteo.ParseSearch(Fixture("search-empty.json")).Count, "ничего не найдено");
            Check(OpenMeteo.SearchUrl("Нью-Йорк").EndsWith("name=%D0%9D%D1%8C%D1%8E-%D0%99%D0%BE%D1%80%D0%BA"), "запрос кодируется в URL");
            Check(OpenMeteo.ForecastUrl(Cities.World[0], "api.open-meteo.com").StartsWith("https://api.open-meteo.com/v1/forecast?latitude=34.0522&longitude=-118.2437"), "координаты в URL — с точкой");
        }

        static void CityLists()
        {
            Eq(100, Cities.World.Length, "городов «динамической погоды»");
            HashSet<string> names = new HashSet<string>();
            foreach (City c in Cities.World)
            {
                Check(names.Add(c.Name), "без повторов: " + c.Name);
                Check(c.Country != "", "страна указана: " + c.Name);
                Check(Math.Abs(c.Lat) <= 90 && Math.Abs(c.Lon) <= 180, "координаты в допустимых пределах: " + c.Name);
            }
            Eq("Лондон, Великобритания", Cities.World[2].MenuLabel, "подпись зарубежного города");
            Eq("Омск", Omsk.MenuLabel, "подпись российского города — без страны");
            Check(Omsk.Same(new City("Омск", "Россия", 54.99, 73.32)), "тот же город при чуть других координатах");
        }

        static void CustomCitiesList()
        {
            CustomCities list = new CustomCities();
            Eq(0, list.Count, "сначала своих городов нет — предустановленных тоже");
            list.Remember(null);
            Eq(0, list.Count, "пустой город не добавляется");

            City london = new City("Лондон", "Великобритания", 51.5085, -0.12574);
            City kazan = new City("Казань", "Россия", 55.7887, 49.1221);
            list.Remember(london);
            list.Remember(kazan);
            list.Remember(new City("Лондон", "Великобритания", 51.5074, -0.1278));   // тот же город, другие координаты
            Eq(2, list.Count, "повторный выбор не создаёт дубль");
            Eq("Лондон", list.Items[1].Name, "повторно выбранный — в конце списка");

            list.AddIfMissing(kazan);
            Eq("Казань", list.Items[0].Name, "AddIfMissing не меняет порядок");

            for (int i = 1; i <= 12; i++) list.Remember(new City("Город" + i, "Тест", i, i));
            Eq(CustomCities.Max, list.Count, "не больше " + CustomCities.Max);
            Eq("Город3", list.Items[0].Name, "вытесняются самые старые");

            list.Remove(new City("Город5", "Тест", 5, 5));
            Check(!list.Contains(new City("Город5", "Тест", 5, 5)), "удаление");
            Eq(CustomCities.Max - 1, list.Count, "после удаления");
        }

        static void Rotation()
        {
            CityRotation rot = new CityRotation(Cities.World, new Random(42));
            int n = Cities.World.Length, rounds = 500;
            string prevCountry = null;
            int sameCountry = 0, badRounds = 0;
            HashSet<string> firsts = new HashSet<string>();
            for (int r = 0; r < rounds; r++)
            {
                HashSet<string> seen = new HashSet<string>();
                for (int i = 0; i < n; i++)
                {
                    City c = rot.Next();
                    if (i == 0) firsts.Add(c.Name);
                    seen.Add(c.Name);
                    if (c.Country == prevCountry) sameCountry++;
                    prevCountry = c.Country;
                }
                if (seen.Count != n) badRounds++;
            }
            Eq(0, badRounds, "каждый круг — все города ровно по разу");
            Eq(0, sameCountry, "два города одной страны подряд");
            Check(firsts.Count > n / 2, "круги начинаются с разных городов (" + firsts.Count + ")");

            City before = rot.Next();
            rot.Restart();
            Check(rot.Next().Country != before.Country, "Restart: новый круг без повтора страны на стыке");
        }

        static void SettingsRoundTrip()
        {
            string path = TempFile();
            Settings s = new Settings();
            s.Home = new City("Владивосток", "Россия", 43.10562, 131.87354);
            s.Position = new Point(8, -1069);
            s.TopMost = true;
            s.Dynamic = true;
            s.Scale = 0.875f;
            s.Custom.Remember(new City("Лондон", "Великобритания", 51.5085, -0.12574));
            s.Custom.Remember(new City("Город|с чертой", "Тест", 1, 2));
            Check(s.Save(path), "сохранение");

            Settings l = Settings.Load(path);
            Check(l.Home != null && l.Home.Same(s.Home), "свой город");
            Eq("Россия", l.Home != null ? l.Home.Country : null, "страна своего города");
            Eq(new Point(8, -1069), l.Position.GetValueOrDefault(), "положение (в т.ч. на мониторе сверху)");
            Eq(true, l.TopMost, "поверх окон");
            Eq(true, l.Dynamic, "динамическая погода");
            Check(l.Scale.HasValue && Math.Abs(l.Scale.Value - 0.875f) < 0.001, "масштаб");
            Check(l.Custom.Contains(s.Home), "выбранный город попадает в свои");
            Eq(3, l.Custom.Count, "свои города");
            Check(l.Custom.Items[1].Name == "Город с чертой", "символ-разделитель в названии не ломает файл");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        static void SettingsLegacy()
        {
            string path = TempFile();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // самая первая версия: только название города, файл с BOM
            File.WriteAllText(path, "city=Омск\r\nx=10\r\ny=20\r\ntopmost=0\r\n", new UTF8Encoding(true));
            Settings l = Settings.Load(path);
            Check(l.Home == null, "город без координат не восстановить — виджет попросит выбрать город");
            Eq(new Point(10, 20), l.Position.GetValueOrDefault(), "положение");
            Check(!l.Scale.HasValue, "масштаб не задан");
            Eq(0, l.Custom.Count, "своих городов нет");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        static void MetNoSymbols()
        {
            Eq(0, MetNo.SymbolToWmo("clearsky_night"), "ясно");
            Eq(1, MetNo.SymbolToWmo("fair_day"), "малооблачно");
            Eq(2, MetNo.SymbolToWmo("partlycloudy_polartwilight"), "переменная облачность");
            Eq(3, MetNo.SymbolToWmo("cloudy"), "облачно");
            Eq(45, MetNo.SymbolToWmo("fog"), "туман");
            Eq(61, MetNo.SymbolToWmo("lightrain"), "слабый дождь");
            Eq(65, MetNo.SymbolToWmo("heavyrain"), "сильный дождь");
            Eq(80, MetNo.SymbolToWmo("lightrainshowers_day"), "слабый ливень");
            Eq(66, MetNo.SymbolToWmo("sleet"), "мокрый снег");
            Eq(Sky.Rain, WeatherCodes.ToSky(MetNo.SymbolToWmo("sleet")), "мокрый снег — анимация дождя");
            Eq(73, MetNo.SymbolToWmo("snow"), "снег");
            Eq(95, MetNo.SymbolToWmo("lightssnowshowersandthunder_night"), "опечатка MET «lightssnow…», гроза важнее снега");
            Eq(85, MetNo.SymbolToWmo("lightssnowshowers_day"), "опечатка MET «lightssnow…» — снегопад");
            Eq(3, MetNo.SymbolToWmo(null), "без символа — облачно");
            Eq(3, MetNo.SymbolToWmo("что-то новое"), "неизвестный символ — облачно");
        }

        static void MetNoFormulas()
        {
            Check(Math.Abs(MetNo.ApparentTemp(7.4, 54.8, 4.5) - 2.1) < 0.1, "+7.4°, 55%, 4.5 м/с → около +2°");
            Check(MetNo.ApparentTemp(30, 80, 1) > 30, "жара и влажность — ощущается жарче");
            Check(MetNo.ApparentTemp(-10, 70, 10) < -15, "мороз и ветер — ощущается холоднее");
            Eq(3 * 3600, MetNo.EstimateUtcOffset(37.6), "Москва по долготе — UTC+3");
            Eq(-8 * 3600, MetNo.EstimateUtcOffset(-118.24), "Лос-Анджелес по долготе — UTC−8");
            Check(MetNo.ForecastUrl(new City("Тест", "", 55.755831, 37.617299)).EndsWith("lat=55.7558&lon=37.6173"), "не больше 4 знаков в координатах");
        }

        static void MetNoParse()
        {
            WeatherData d = MetNo.ParseForecast(Moscow, Fixture("metno.json"), 10800);
            Eq(MetNo.Name, d.Source, "источник");
            Eq(7.4, d.Temp, "температура");
            Eq(55, d.Humidity, "влажность округляется");
            Eq(4.5, d.Wind, "ветер");
            Check(Math.Abs(d.Feels - 2.1) < 0.1, "ощущается — по формуле Стедмана");
            Eq(0, d.Code, "clearsky_night → ясно");
            Eq(false, d.IsDay, "ночь по суффиксу _night");
            Eq(10800, d.UtcOffset, "часовой пояс берётся извне");
            Eq(9, d.Hours.Count, "часы — точки с часовым символом в пределах суток");
            if (d.Hours.Count > 0)
            {
                Eq(new DateTime(2026, 10, 25, 16, 0, 0), d.Hours[0].Utc, "первый час");
                Eq(-1, d.Hours[0].Precip, "вероятность осадков неизвестна");
                Eq(false, d.Hours[0].IsDay, "ночь");
            }
            Eq(new DateTime(2026, 10, 26), d.Days.Count > 0 ? d.Days[0].Date : DateTime.MinValue, "дата дня");
            Eq(3, d.Days.Count, "3 дня прогноза");
            if (d.Days.Count == 3)
            {
                Eq("Пн, 26", d.Days[0].Label, "день 1");
                Eq("Вт, 27", d.Days[1].Label, "день 2");
                Eq("Ср, 28", d.Days[2].Label, "день 3");
                foreach (DayForecast f in d.Days)
                    Check(f.Max >= f.Min && f.Max < 40 && f.Min > -40, "разумные max/min: " + f.Label);
            }
        }

        static void Cache()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WeatherWidget.Tests", Guid.NewGuid().ToString("N"));
            WeatherCache cache = new WeatherCache(dir);
            City c = Moscow;
            Check(cache.Load(c, TimeSpan.FromDays(3)) == null, "пустой кэш");

            WeatherData d = OpenMeteo.ParseForecast(c, Fixture("forecast.json"));
            d.FetchedUtc = DateTime.UtcNow.AddHours(-2);
            cache.Save(d);
            WeatherData l = cache.Load(c, TimeSpan.FromDays(3));
            Check(l != null, "загрузка");
            if (l != null)
            {
                Eq(d.Temp, l.Temp, "температура");
                Eq(d.Feels, l.Feels, "ощущается");
                Eq(d.Code, l.Code, "код");
                Eq(d.Sky, l.Sky, "небо");
                Eq(d.IsDay, l.IsDay, "день/ночь");
                Eq(d.UtcOffset, l.UtcOffset, "часовой пояс");
                Eq(OpenMeteo.Name, l.Source, "источник");
                Check(Math.Abs((l.FetchedUtc - d.FetchedUtc).TotalSeconds) < 1, "время получения");
                Eq(d.Days.Count, l.Days.Count, "дни прогноза");
                if (l.Days.Count > 0) Eq("Пн, 26", l.Days[0].Label, "подпись дня");
                if (l.Days.Count > 0) Eq(new DateTime(2026, 10, 26), l.Days[0].Date, "дата дня");
                Eq(d.Hours.Count, l.Hours.Count, "часы прогноза");
                if (l.Hours.Count > 0)
                {
                    Eq(d.Hours[0].Utc, l.Hours[0].Utc, "время часа");
                    Eq(DateTimeKind.Utc, l.Hours[0].Utc.Kind, "время часа — UTC");
                    Eq(d.Hours[0].Temp, l.Hours[0].Temp, "температура часа");
                    Eq(d.Hours[0].Precip, l.Hours[0].Precip, "вероятность осадков");
                    Eq(d.Hours[0].Sky, l.Hours[0].Sky, "небо часа");
                    Eq(d.Hours[0].IsDay, l.Hours[0].IsDay, "день/ночь часа");
                }
                Check(!l.Stale, "сам кэш не помечает данные устаревшими");
            }
            Check(Directory.GetFiles(dir, "*.tmp").Length == 0, "временный файл не остаётся");
            cache.Save(d);
            Check(cache.Load(c, TimeSpan.FromDays(3)) != null, "перезапись поверх старого файла");
            Check(cache.Load(c, TimeSpan.FromHours(1)) == null, "старше допустимого — не используется");
            Check(cache.Load(Spb, TimeSpan.FromDays(3)) == null, "другой город — свой файл");

            // кэш прошлой версии: дни без даты, без часов
            File.WriteAllText(Directory.GetFiles(dir)[0], "fetched=" + DateTime.UtcNow.ToString("o") + "\ntemp=5\ncode=3\nday=Пн, 26|Cloudy|8|3\n", Encoding.UTF8);
            WeatherData legacy = cache.Load(c, TimeSpan.FromDays(3));
            Check(legacy != null && legacy.Days.Count == 1 && legacy.Days[0].Date == DateTime.MinValue && legacy.Hours.Count == 0,
                "кэш прошлой версии читается: день без даты, без часов");

            File.WriteAllText(Directory.GetFiles(dir)[0], "мусор\nfetched=вчера\n", Encoding.UTF8);
            Check(cache.Load(c, TimeSpan.FromDays(3)) == null, "повреждённый файл — null, а не ошибка");
            Directory.Delete(dir, true);
        }

        static void ServiceFallback()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WeatherWidget.Tests", Guid.NewGuid().ToString("N"));
            bool omUp = true, metUp = true;
            int omCalls = 0, metCalls = 0;
            string omJson = Fixture("forecast.json"), metJson = Fixture("metno.json");
            Func<string, string> fakeNet = delegate (string url)
            {
                if (url.Contains("open-meteo")) { omCalls++; if (omUp) return omJson; }
                else if (url.Contains("met.no")) { metCalls++; if (metUp) return metJson; }
                throw new System.Net.WebException("нет связи");
            };
            WeatherService svc = new WeatherService(fakeNet, new WeatherCache(dir), 0);
            City moscow = Moscow;

            WeatherData d = svc.Get(moscow);
            Check(d != null && d.Source == OpenMeteo.Name && !d.Stale, "всё работает — Open-Meteo");
            Eq(0, metCalls, "резерв не трогаем, если основной ответил");

            omUp = false;
            d = svc.Get(moscow);
            Check(d != null && d.Source == MetNo.Name && !d.Stale, "Open-Meteo упал — MET Norway");
            Eq(10800, d != null ? d.UtcOffset : 0, "часовой пояс для MET — последний известный от Open-Meteo");
            Eq(1 + OpenMeteo.ForecastHosts.Length, omCalls, "Open-Meteo — при сбое пробуем каждый адрес");

            metUp = false;
            d = svc.Get(moscow);
            Check(d != null && d.Stale, "оба упали — кэш, помеченный как устаревший");
            Eq(MetNo.Name, d != null ? d.Source : null, "в кэше — последние полученные данные");

            Check(svc.Get(Spb) == null, "оба упали и кэша нет — null");

            // резервные данные или кэш — повторить попозже, чтобы вернуться на Open-Meteo
            WeatherData om = new WeatherData(); om.Source = OpenMeteo.Name;
            WeatherData met = new WeatherData(); met.Source = MetNo.Name;
            WeatherData old = new WeatherData(); old.Source = OpenMeteo.Name; old.Stale = true;
            Check(!WeatherService.NeedsRetry(om), "Open-Meteo — повтор не нужен");
            Check(WeatherService.NeedsRetry(met), "MET Norway — повторить, вдруг Open-Meteo уже ответит");
            Check(WeatherService.NeedsRetry(old) && WeatherService.NeedsRetry(null), "кэш или ничего — повторить");

            // Windows запускает виджет с ключом — по нему первая загрузка ждёт, пока поднимется сеть
            Eq("\"C:\\Погода\\WeatherWidget.exe\" --autostart", AutoStart.Command(@"C:\Погода\WeatherWidget.exe"), "команда автозапуска — путь в кавычках и ключ");

            // новый запуск программы: часовой пояс для MET берётся из кэша Open-Meteo, иначе — оценка по долготе
            omUp = true;
            WeatherService first = new WeatherService(fakeNet, new WeatherCache(dir), 0);
            first.Get(Spb);   // в кэше Петербурга — данные Open-Meteo
            omUp = false; metUp = true;
            WeatherService restarted = new WeatherService(fakeNet, new WeatherCache(dir), 0);
            WeatherData spb = restarted.Get(Spb);
            Eq(10800, spb != null ? spb.UtcOffset : 0, "пояс из кэша");
            WeatherData omsk = restarted.Get(Omsk);
            Eq(21600, omsk.UtcOffset, "Омск без кэша через MET Norway");
            Eq(0, omsk.Local(new DateTime(2026, 12, 15, 18, 0, 0, DateTimeKind.Utc)).Hour, "полночь в Омске");
            WeatherService again = new WeatherService(fakeNet, new WeatherCache(dir), 0);
            Eq(10800, again.Get(Spb).UtcOffset, "MET не затёр известный часовой пояс Петербурга");
            WeatherData la = restarted.Get(Cities.World[0]);
            Eq(-8 * 3600, la != null ? la.UtcOffset : 0, "пояс по долготе, если ничего не известно");
            Directory.Delete(dir, true);
        }

        // Без VPN основной адрес Open-Meteo бывает заблокирован, а соседние серверы отвечают тем же прогнозом
        static void OpenMeteoMirror()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WeatherWidget.Tests", Guid.NewGuid().ToString("N"));
            string omJson = Fixture("forecast.json");
            List<string> down = new List<string> { "api.open-meteo.com" };
            List<string> calls = new List<string>();
            Func<string, string> net = delegate (string url)
            {
                string host = new Uri(url).Host;
                lock (calls) calls.Add(host);
                if (down.Contains(host)) throw new System.Net.WebException("Время ожидания операции истекло");
                if (host.EndsWith("open-meteo.com")) return omJson;
                throw new System.Net.WebException("нет связи");
            };
            WeatherService svc = new WeatherService(net, new WeatherCache(dir), 0);

            WeatherData d = svc.Get(Moscow);
            Check(d != null && d.Source == OpenMeteo.Name && !d.Stale, "основной заблокирован — данные Open-Meteo с запасного адреса");
            Eq("api.open-meteo.com," + OpenMeteo.ForecastHosts[1], string.Join(",", calls.ToArray()), "сначала основной, потом запасной");

            calls.Clear();
            svc.Get(Spb);
            Eq(OpenMeteo.ForecastHosts[1], string.Join(",", calls.ToArray()), "в следующий раз — сразу запасной, без ожидания основного");

            calls.Clear();
            new WeatherService(net, new WeatherCache(dir), 0).Get(Spb);
            Eq(OpenMeteo.ForecastHosts[1], string.Join(",", calls.ToArray()), "после перезапуска — тоже сразу запасной");

            // между адресами Open-Meteo не ждём: следующий — другой сервер
            calls.Clear();
            down.Add(OpenMeteo.ForecastHosts[1]);
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            d = new WeatherService(net, new WeatherCache(dir), 2000).Get(Spb);
            Check(d != null && d.Source == OpenMeteo.Name && sw.ElapsedMilliseconds < 1000, "переход на другой адрес — без паузы (" + sw.ElapsedMilliseconds + " мс)");
            down.Remove(OpenMeteo.ForecastHosts[1]);

            // запасные перестали отвечать, а основной ожил (включили VPN) — по кругу дошли до него и запомнили
            down.Clear();
            down.Add(OpenMeteo.ForecastHosts[1]);
            down.Add(OpenMeteo.ForecastHosts[2]);
            calls.Clear();
            d = svc.Get(Moscow);
            Check(d != null && d.Source == OpenMeteo.Name, "основной снова работает — данные с него");
            Eq(OpenMeteo.ForecastHosts[1] + "," + OpenMeteo.ForecastHosts[2] + ",api.open-meteo.com", string.Join(",", calls.ToArray()), "запасные по кругу, потом основной");
            calls.Clear();
            svc.Get(Spb);
            Eq("api.open-meteo.com", string.Join(",", calls.ToArray()), "дальше — снова основной");
            Directory.Delete(dir, true);
        }

        // Источник не ответил — причина уходит в журнал, но одна и та же ошибка не чаще раза в 10 минут
        static void SourceFailures()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WeatherWidget.Tests", Guid.NewGuid().ToString("N"));
            string omError = "(429) Too Many Requests";
            bool metUp = true;
            Func<string, string> net = delegate (string url)
            {
                if (url.Contains("open-meteo")) throw new System.Net.WebException(omError);
                if (metUp) return Fixture("metno.json");
                throw new System.Net.WebException("нет связи");
            };
            List<string> log = new List<string>();
            WeatherService svc = new WeatherService(net, new WeatherCache(dir), 0);
            svc.Failed = delegate(string m) { lock (log) log.Add(m); };

            WeatherData d = svc.Get(Moscow);
            Check(d != null && d.Source == MetNo.Name, "Open-Meteo упал — данные от MET Norway");
            Eq(1, log.Count, "одна запись на обе попытки");
            Eq("Open-Meteo, Москва: WebException: (429) Too Many Requests", log.Count > 0 ? log[0] : null, "источник, город и причина");

            svc.Get(Spb);
            Eq(1, log.Count, "та же ошибка (в другом городе) — не чаще раза в 10 минут");

            omError = "Время ожидания операции истекло";
            svc.Get(Moscow);
            Eq(2, log.Count, "другая ошибка — пишется сразу");

            metUp = false;
            svc.Get(Moscow);
            Check(log.Count == 3 && log[2].StartsWith("MET Norway, Москва: WebException: нет связи"), "сбой запасного источника — тоже");

            // обрыв связи посреди ответа: ошибка разбора несёт весь JSON — в журнал только начало
            metUp = true;
            string metJson = Fixture("metno.json");
            Func<string, string> cut = delegate (string url)
            {
                if (url.Contains("open-meteo")) throw new System.Net.WebException(omError);
                return metJson.Substring(0, metJson.Length - 10);
            };
            WeatherService svc2 = new WeatherService(cut, new WeatherCache(dir), 0);
            List<string> log2 = new List<string>();
            svc2.Failed = delegate(string m) { lock (log2) log2.Add(m); };
            svc2.Get(Moscow);
            string metLine = log2.Find(delegate(string m) { return m.StartsWith("MET Norway"); });
            Check(metLine != null && metLine.Length < 400, "обрезанный ответ — короткая запись в журнале");

            svc.Failed = null;
            svc.Get(Spb);   // без журнала — не падает
            Directory.Delete(dir, true);
        }

        // Медленный или зависший сервис не должен задерживать погоду: через metDelay подключается
        // запасной источник, дольше totalTimeout не ждём (тогда кэш)
        static void SlowNetwork()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WeatherWidget.Tests", Guid.NewGuid().ToString("N"));
            string omJson = Fixture("forecast.json"), metJson = Fixture("metno.json");
            WeatherCache cache = new WeatherCache(dir);
            int metCalls = 0;
            WeatherService fast = new WeatherService(delegate(string url)
            {
                if (!url.Contains("open-meteo")) System.Threading.Interlocked.Increment(ref metCalls);
                return omJson;
            }, cache, 0, 10000, 20000);
            Eq(OpenMeteo.Name, fast.Get(Moscow).Source, "быстрый Open-Meteo");
            Eq(0, metCalls, "запасной не трогаем, если основной ответил быстро");

            // Держим основной источник до получения резервного ответа.
            using (var release = new System.Threading.ManualResetEvent(false))
            using (var done = new System.Threading.ManualResetEvent(false))
            {
                WeatherService slow = new WeatherService(delegate(string url)
                {
                    if (!url.Contains("open-meteo")) return metJson;
                    release.WaitOne(15000);
                    return omJson;
                }, cache, 0, 50, 10000);
                WeatherData d = slow.Get(Moscow, delegate { done.Set(); });
                release.Set();
                Check(d != null && d.Source == MetNo.Name, "при блокировке основного отвечает резервный");
                Check(done.WaitOne(10000), "поздний основной ответ обработан");
            }

            int attempts = 0;
            WeatherService failed = new WeatherService(delegate(string url)
            {
                if (!url.Contains("open-meteo")) return metJson;
                System.Threading.Interlocked.Increment(ref attempts);
                throw new System.Net.WebException("нет связи");
            }, cache, 0, 10000, 20000);
            Eq(MetNo.Name, failed.Get(Moscow).Source, "после отказа подключается резервный");
            Eq(OpenMeteo.ForecastHosts.Length, attempts, "до резервного проверены основные адреса");

            using (var done = new System.Threading.ManualResetEvent(false))
            {
                // У резервного источника может остаться ещё одна попытка после ответа основного.
                var release = new System.Threading.Tasks.TaskCompletionSource<bool>();
                WeatherService blocked = new WeatherService(delegate(string url)
                {
                    release.Task.Wait(15000);
                    if (url.Contains("open-meteo")) return omJson;
                    throw new System.Net.WebException("нет связи");
                }, cache, 0, 50, 150);
                WeatherData d = blocked.Get(Moscow, delegate { done.Set(); });
                release.SetResult(true);
                Check(d != null && d.Stale, "оба зависли — возвращается кэш");
                Check(done.WaitOne(10000), "после таймаута свежий ответ заменяет кэш");
            }
            Directory.Delete(dir, true);
        }

        // Сеть после включения скачет: Open-Meteo отвечает уже после MET Norway — его ответ не пропадает
        static void LateAnswer()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WeatherWidget.Tests", Guid.NewGuid().ToString("N"));
            string omJson = Fixture("forecast.json"), metJson = Fixture("metno.json");
            int omDelay = 0, metDelay = 0;
            Func<string, string> net = delegate (string url)
            {
                bool om = url.Contains("open-meteo");
                System.Threading.Thread.Sleep(om ? omDelay : metDelay);
                return om ? omJson : metJson;
            };
            WeatherCache cache = new WeatherCache(dir);
            WeatherService svc = new WeatherService(net, cache, 0, 300, 1500);
            List<WeatherData> late = new List<WeatherData>();
            Action<WeatherData> onLate = delegate (WeatherData x) { lock (late) late.Add(x); };

            omDelay = 800;   // Open-Meteo медленный, MET Norway успел первым
            WeatherData d = svc.Get(Moscow, onLate);
            Check(d != null && d.Source == MetNo.Name, "сначала — MET Norway");
            System.Threading.Thread.Sleep(1000);
            lock (late) Check(late.Count == 1 && late[0].Source == OpenMeteo.Name, "опоздавший Open-Meteo пришёл следом");
            Eq(OpenMeteo.Name, cache.Load(Moscow, TimeSpan.MaxValue).Source, "и он же в кэше");

            lock (late) late.Clear();
            omDelay = 2500; metDelay = 3000;   // оба не успели к общему лимиту (Open-Meteo — к 2,5 с, MET Norway — к 3,3 с)
            d = svc.Get(Moscow, onLate);
            Check(d != null && d.Stale, "пока — кэш");
            System.Threading.Thread.Sleep(1300);
            lock (late) Check(late.Count == 1 && late[0].Source == OpenMeteo.Name, "Open-Meteo пришёл первым из опоздавших");
            System.Threading.Thread.Sleep(800);
            lock (late) Eq(1, late.Count, "MET Norway после Open-Meteo уже не подставляем");
            Eq(OpenMeteo.Name, cache.Load(Moscow, TimeSpan.MaxValue).Source, "кэш не затёрт резервным");

            lock (late) late.Clear();
            omDelay = 0; metDelay = 0;
            d = svc.Get(Moscow, onLate);
            System.Threading.Thread.Sleep(300);
            Check(d.Source == OpenMeteo.Name && late.Count == 0, "Open-Meteo вовремя — опоздавших нет");

            Check(!WeatherService.Better(d, d), "Open-Meteo не лучше Open-Meteo");
            Directory.Delete(dir, true);
        }

        static void AgeAndNotes()
        {
            Eq("только что", Format.Age(TimeSpan.FromSeconds(20)), "секунды");
            Eq("25 мин назад", Format.Age(TimeSpan.FromMinutes(25.7)), "минуты");
            Eq("3 ч назад", Format.Age(TimeSpan.FromHours(3.9)), "часы");
            Eq("2 дн. назад", Format.Age(TimeSpan.FromDays(2.5)), "дни");

            WeatherData d = new WeatherData();
            d.Source = OpenMeteo.Name;
            Eq("", Advice.SourceNote(d, DateTime.UtcNow), "обычные данные — без приписки");
            d.Source = MetNo.Name;
            Check(Advice.SourceNote(d, DateTime.UtcNow).Contains("MET Norway"), "резервный источник указан");
            d.Stale = true;
            d.FetchedUtc = DateTime.UtcNow.AddHours(-5);
            Check(Advice.SourceNote(d, DateTime.UtcNow).Contains("Нет связи — показаны данные 5 ч назад"), "устаревшие данные");
        }

        // Регрессия: при создании окна кадр уходил в Windows с размером без рамки,
        // и окно навсегда «ужималось» на 18×29 пикселей. Окно на долю секунды появляется на экране.
        static void WindowSizeOnStart()
        {
            foreach (float scale in new float[] { 1f, 0.654f, 0.8f, 2f })
            {
                string path = TempFile();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "city=Омск\ncountry=Россия\nlat=54.9885\nlon=73.3242\nscale=" + scale.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n");
                using (WeatherForm f = new WeatherForm(path))
                {
                    f.Show();
                    System.Windows.Forms.Application.DoEvents();
                    Size want = new Size((int)Math.Round(240 * scale), (int)Math.Round(440 * scale));
                    // окно выше экрана Windows не даёт (на сервере CI экран 1024×768) — такой масштаб не проверить
                    if (want.Height <= System.Windows.Forms.SystemInformation.MaxWindowTrackSize.Height)
                        Eq(want, f.ClientSize, "размер окна при масштабе " + scale);
                    f.Hide();
                }
                Directory.Delete(Path.GetDirectoryName(path), true);
            }
        }

        static void FirstStart()
        {
            string path = TempFile();   // настроек нет
            using (WeatherForm f = new WeatherForm(path))
            {
                Check(f.Home == null, "город не выбран");
                Eq(0, f.Custom.Count, "предустановленных городов нет");
                using (Bitmap b = f.RenderPreview(null, false, 0))
                    Check(b.Width == 240, "карточка «Выберите город» рисуется");
            }
            string dir = Path.GetDirectoryName(path);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static void Picker()
        {
            string path = TempFile();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "city=Омск\ncountry=Россия\nlat=54.9885\nlon=73.3242\n" +
                "fav=Лондон|Великобритания|51.5085|-0.12574\nfav=Владивосток|Россия|43.10562|131.87354\n", Encoding.UTF8);
            using (WeatherForm f = new WeatherForm(path))
            using (CityPicker p = new CityPicker(f))
            {
                int own, results, nothing;
                using (Bitmap b = p.RenderPreview("", null)) own = b.Height;
                using (Bitmap b = p.RenderPreview("Берлин", OpenMeteo.ParseSearch(Fixture("search.json")))) results = b.Height;
                using (Bitmap b = p.RenderPreview("Ыыыыы", new List<GeoResult>())) nothing = b.Height;
                Check(own > results, "свои города (3) — панель выше, чем с 2 результатами поиска (" + own + " > " + results + ")");
                Check(nothing < results, "«Ничего не найдено» — панель ниже (" + nothing + " < " + results + ")");
                using (Bitmap b = p.RenderPreview("", null))
                    Check(b.GetPixel(2, 2).A == 0 && b.GetPixel(b.Width / 2, b.Height / 2).A > 200, "вокруг прозрачно, панель непрозрачная");
            }
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        static void Tooltip()
        {
            using (TipWindow tip = new TipWindow())
            {
                int shortW, longW, longH, shortH;
                using (Bitmap b = tip.RenderPreview("", "Страна: Россия")) { shortW = b.Width; shortH = b.Height; }
                string longText = "Очень длинная строка подсказки, которая не должна растягивать окно на пол-экрана, а переносится";
                using (Bitmap b = tip.RenderPreview("Как ощущается", longText)) { longW = b.Width; longH = b.Height; }
                Check(longW <= 340 + 2 * 12 + 2 * Theme.PanelShadow + 2, "длинный текст переносится, ширина ограничена (" + longW + ")");
                Check(longH > shortH, "с заголовком и переносом подсказка выше");
                using (Bitmap b = tip.RenderPreview("", "Страна: Россия"))
                    Check(b.GetPixel(1, 1).A == 0 && b.GetPixel(b.Width / 2, b.Height / 2).A > 200, "вокруг прозрачно, панель непрозрачная");
                Check(shortW < longW, "короткая подсказка — узкая");
            }
        }

        static void English()
        {
            string path = TempFile();
            L.Use("en");
            try
            {
                Eq("Thunderstorm", WeatherCodes.Describe(95), "описание погоды");
                Eq("Rain from 21:00 (80%) — take an umbrella.", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 3, 61, 80), Now1830), "дождь впереди");
                Eq("Snow from 21:00 (60%).", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 3, 73, 60), Now1830), "снег впереди");
                Eq("Rain soon (70%) — take an umbrella.", Advice.PrecipNote(WithHours(Sky.Cloudy, 16, 0, 61, 70), Now1830), "дождь скоро");
                Eq("Take an umbrella — rain until 20:00.", Advice.PrecipNote(WithHours(Sky.Rain, 16, 0, 61, 90, 1, 61, 90), Now1830), "идёт дождь");
                Eq("25 min ago", Format.Age(TimeSpan.FromMinutes(25)), "давность");
                Eq("Sun, 25", L.DayLabel(new DateTime(2026, 10, 25)), "подпись дня");
                Check(Advice.TipText(OpenMeteo.ParseForecast(Moscow, Fixture("forecast.json"))).StartsWith("Feels like "), "подсказка");
                Eq("London", Cities.World[2].Name, "города «динамической погоды»");
                Eq(100, Cities.World.Length, "те же 100 городов");
                Check(OpenMeteo.SearchUrl("Paris").Contains("language=en"), "поиск городов по-английски");
                Eq("Mon, 26", OpenMeteo.ParseForecast(Moscow, Fixture("forecast.json")).Days[0].Label, "дни прогноза по-английски");

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "city=Омск\ncountry=Россия\nlat=54.9885\nlon=73.3242\n", Encoding.UTF8);
                using (WeatherForm f = new WeatherForm(path))
                {
                    f.NamesDownload = delegate(string url) { throw new System.Net.WebException("нет сети"); };
                    Eq("Weather", f.Text, "без выбора в меню — язык Windows (здесь английский)");
                    f.SetLanguage("ru");
                    Check(!L.English, "переключение на русский");
                    Eq("Погода", f.Text, "заголовок окна");
                }
                Eq("ru", Settings.Load(path).Lang, "выбор сохраняется в настройки");
                L.Use("en");
                using (WeatherForm f = new WeatherForm(path))
                    Check(!L.English, "при запуске берётся язык из настроек");
            }
            finally { L.Use("ru"); }
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        const string OmskSearchRu = "{\"results\":[{\"id\":1496153,\"name\":\"Омск\",\"latitude\":54.99244,\"longitude\":73.36859,\"country\":\"Россия\"}," +
            "{\"id\":1496150,\"name\":\"Омский\",\"latitude\":55.10402,\"longitude\":73.34691,\"country\":\"Россия\"}]}";
        const string OmskEn = "{\"id\":1496153,\"name\":\"Omsk\",\"latitude\":54.99244,\"longitude\":73.36859,\"country\":\"Russia\"}";

        // Сервер для перевода Омска: поиск по-русски и город по номеру по-английски
        static string OmskServer(string url)
        {
            if (url.Contains("/v1/search") && url.Contains("language=ru")) return OmskSearchRu;
            if (url.Contains("/v1/get?id=1496153&language=en")) return OmskEn;
            throw new System.Net.WebException("неожиданный запрос: " + url);
        }

        static void CityNamesTranslate()
        {
            Func<string, string> offline = delegate(string url) { throw new System.Net.WebException("нет сети"); };
            City omsk = new City("Омск", "Россия", 54.99244, 73.36859);
            Eq("ru", omsk.Lang, "язык названия угадывается по буквам");
            Eq("en", new City("Omsk", "Russia", 0, 0).Lang, "латиница — английский");
            Check(CityNames.Translate(omsk, "ru", offline) == omsk, "язык тот же — без запросов");

            City london = CityNames.Translate(new City("Лондон", "Британия", 51.50853, -0.12574), "en", offline);
            Eq("London, United Kingdom", london.MenuLabel, "город из встроенного списка — без сети");
            Eq(51.50853, london.Lat, "координаты прежние (кэш погоды не теряется)");

            City t = CityNames.Translate(omsk, "en", OmskServer);
            Eq("Omsk", t != null ? t.Name : null, "поиск по-русски, затем название по номеру GeoNames");
            Eq("Russia", t.Country, "страна по-английски");
            Eq("en", t.Lang, "язык названия");
            Eq(1496153, t.Id, "номер GeoNames запоминается");
            Eq(54.99244, t.Lat, "координаты прежние");

            City known = new City("Омск", "Россия", 54.99244, 73.36859, "ru", 1496153);
            Eq("Omsk", CityNames.Translate(known, "en", delegate(string url)
            {
                if (url.Contains("/v1/search")) throw new System.Net.WebException("поиск не нужен");
                return OmskServer(url);
            }).Name, "номер известен — сразу по номеру");

            Check(CityNames.Translate(omsk, "en", offline) == null, "нет сети — null, попробовать позже");
            City none = CityNames.Translate(new City("Деревня", "Россия", 10, 10), "en", delegate(string url) { return "{}"; });
            Check(none != null && none.Name == "Деревня" && none.Lang == "en", "перевода нет — название прежнее, больше не спрашиваем");

            Eq(1496153, OpenMeteo.ParseSearch(OmskSearchRu, "ru")[0].City.Id, "номер GeoNames из поиска");
            Check(OpenMeteo.CityUrl(1496153, "en").EndsWith("/v1/get?id=1496153&language=en"), "запрос города по номеру");

            // свой город и выбранный город заменяются, порядок и настройки сохраняются
            string path = TempFile();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "city=Омск\ncountry=Россия\nlat=54.99244\nlon=73.36859\n" +
                "fav=Омск|Россия|54.99244|73.36859\nfav=Лондон|Британия|51.50853|-0.12574\n", Encoding.UTF8);
            using (WeatherForm f = new WeatherForm(path))
            {
                f.ApplyTranslations(new List<City[]> { new City[] { f.Custom.Items[0], t }, new City[] { f.Custom.Items[1], london } });
                Eq("Omsk", f.Home.Name, "выбранный город переведён");
                Eq("Omsk", f.Custom.Items[0].Name, "свой город переведён, порядок прежний");
                Eq("London", f.Custom.Items[1].Name, "второй свой город");
            }
            Settings s = Settings.Load(path);
            Eq("Omsk", s.Home.Name, "сохранено в настройки");
            Eq("en", s.Home.Lang, "язык названия выбранного города сохраняется");
            Eq(1496153, s.Custom.Items[0].Id, "номер GeoNames сохраняется");
            Eq("en", s.Custom.Items[1].Lang, "язык названия своего города сохраняется");
            Eq(2, s.Custom.Count, "городов не прибавилось");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        static GeoResult Geo(string name, string country, double lat, double lon, long population)
        {
            GeoResult g = new GeoResult();
            g.City = new City(name, country, lat, lon);
            g.Label = name + ", " + country;
            g.Population = population;
            return g;
        }

        static void Typos()
        {
            Eq(1, CitySuggest.Distance("sidney", "sydney"), "одна замена");
            Eq(1, CitySuggest.Distance("londno", "london"), "перестановка соседних букв — одна правка");
            Eq(1, CitySuggest.Distance("londn", "london"), "пропущенная буква");
            Eq(3, CitySuggest.Distance("", "abc"), "пустая строка");
            Eq("санкт петербург", CitySuggest.Normalize(" Санкт-Петербург "), "регистр, дефис, пробелы");
            Eq("орел", CitySuggest.Normalize("Орёл"), "ё = е");
            Eq("йошкар ола", CitySuggest.Normalize("Йошкар-Ола"), "й не превращается в и");
            Eq("malmo", CitySuggest.Normalize("Malmö"), "без диакритики");

            Check(KnownCities.All.Count > 2500, "встроенный список городов загружен (" + KnownCities.All.Count + ")");
            Check(KnownCities.All.Exists(c => c.Id == 524901 && c.NameRu == "Москва" && c.NameEn == "Moscow"), "Москва есть на обоих языках");

            List<GeoResult> g = CitySuggest.Find("Sidney", "en", 5);
            Eq("Sydney, Australia", g.Count > 0 ? g[0].Label : "", "Sidney → Сидней в Австралии");
            Eq(1, g[0].Typos, "одна опечатка");
            g = CitySuggest.Find("Londn", "ru", 5);
            Eq("Лондон", g.Count > 0 ? g[0].City.Name : "", "Londn → Лондон, название на языке интерфейса");
            Eq(2643743, g[0].City.Id, "номер GeoNames — для перевода при смене языка");
            Eq("ru", g[0].City.Lang, "язык названия");
            g = CitySuggest.Find("Barselona", "en", 5);
            Eq("Barcelona, Spain", g.Count > 0 ? g[0].Label : "", "из двух Барселон первая — крупнее");
            g = CitySuggest.Find("Санкт-Питербург", "ru", 5);
            Eq("Санкт-Петербург", g.Count > 0 ? g[0].City.Name : "", "опечатка по-русски");
            g = CitySuggest.Find("Сидней", "en", 5);
            Eq("Sydney", g.Count > 0 ? g[0].City.Name : "", "по-русски при английском интерфейсе");
            g = CitySuggest.Find("Новосибирс", "ru", 5);
            Check(g.Count > 0 && g[0].City.Name == "Новосибирск" && g[0].Typos == 0, "недописанное название — без опечаток");
            Eq(0, CitySuggest.Find("Sid", "en", 5).Count, "короткий запрос — без подсказок");
            Eq(0, CitySuggest.Find("Qwxzvbnm", "en", 5).Count, "ничего похожего");

            // смешивание с ответом сервера
            List<GeoResult> sidneys = new List<GeoResult> { Geo("Sidney", "United States", 40.28, -84.15, 20858), Geo("Sidney", "United States", 47.71, -104.15, 6346) };
            List<GeoResult> m = CitySuggest.Merge(sidneys, CitySuggest.Find("Sidney", "en", 5), 8);
            Eq("Sydney", m[0].City.Name, "подсказка крупнее найденного — первой");
            Eq("Sidney", m[1].City.Name, "дальше — ответ сервера");
            List<GeoResult> london = new List<GeoResult> { Geo("London", "United Kingdom", 51.50853, -0.12574, 8961989) };
            m = CitySuggest.Merge(london, CitySuggest.Find("Londn", "en", 5), 8);
            Eq("London", m[0].City.Name, "сервер нашёл крупный город — он первый");
            Eq(1, m.FindAll(x => x.City.SamePlace(london[0].City)).Count, "без повторов");
            m = CitySuggest.Merge(new List<GeoResult>(), CitySuggest.Find("Barselona", "en", 5), 8);
            Check(m.Count > 0 && m[0].City.Name == "Barcelona", "сервер ничего не нашёл — подсказки");
            m = CitySuggest.Merge(null, CitySuggest.Find("Barselona", "en", 5), 8);
            Check(m != null && m[0].City.Name == "Barcelona", "нет связи — подсказки всё равно есть");
            Check(CitySuggest.Merge(null, new List<GeoResult>(), 8) == null, "нет связи и подсказок — «нет связи»");
            Eq(8, CitySuggest.Merge(london, CitySuggest.Find("Londn", "en", 5), 1).Count + 7, "не больше max строк");
            Eq(8961989L, OpenMeteo.ParseSearch("{\"results\":[{\"id\":2643743,\"name\":\"London\",\"latitude\":51.5,\"longitude\":-0.12,\"population\":8961989}]}", "en")[0].Population, "население из ответа сервера");

            using (WeatherForm f = new WeatherForm(TempFile()))
            using (CityPicker p = new CityPicker(f))
            using (Bitmap b = p.RenderPreview("Sidney", CitySuggest.Merge(sidneys, CitySuggest.Find("Sidney", "en", 5), 8)))
                Check(b.Height > 150, "панель с подсказкой рисуется");
        }

        static void ImperialUnits()
        {
            string path = TempFile();
            Units.Use("imperial");
            L.Use("en");
            try
            {
                Eq("68°", Format.Deg(20), "20 °C = 68 °F, без плюса");
                Eq("14°", Format.Deg(-10), "-10 °C = 14 °F");
                Eq("-4°", Format.Deg(-20), "ниже нуля по Фаренгейту — с минусом");
                Eq("32°", Format.Deg(0), "ноль по Цельсию");
                Eq("10 mph", Units.Wind(4.5), "4.5 м/с ≈ 10 миль/ч");
                WeatherData d = OpenMeteo.ParseForecast(Moscow, Fixture("forecast.json"));
                string tip = Advice.TipText(d);
                Check(tip.StartsWith("Feels like 39°F") && tip.Contains("Wind 9 mph"), "подсказка в °F и mph: " + tip.Split('\n')[0]);
                Check(tip.Contains("Cold — a warm jacket"), "совет по одежде — по-прежнему по °C (ощущается +3.9 °C)");

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "city=Омск\ncountry=Россия\nlat=54.9885\nlon=73.3242\n", Encoding.UTF8);
                using (WeatherForm f = new WeatherForm(path))
                {
                    Check(Units.Imperial, "без выбора в меню — как в Windows (здесь °F)");
                    f.SetUnits("metric");
                    Check(!Units.Imperial, "переключение на °C");
                    Eq("+20°", Format.Deg(20), "снова по Цельсию");
                }
                Eq("metric", Settings.Load(path).Units, "выбор сохраняется в настройки");
                Units.Use("imperial");
                using (WeatherForm f = new WeatherForm(path))
                    Check(!Units.Imperial, "при запуске берутся единицы из настроек");
                Units.Use("metric");
                Eq("4.5 m/s", Units.Wind(4.5), "метрические — м/с");
            }
            finally { Units.Use("metric"); L.Use("ru"); }
            Eq("4.5 м/с", Units.Wind(4.5), "по-русски");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        static void UpdateCheck()
        {
            string rel = "{\"tag_name\":\"v1.2.0\",\"html_url\":\"https://github.com/owner/weather/releases/tag/v1.2.0\"}";
            UpdateInfo u = Updates.Newer(rel, "1.1.0");
            Eq("1.2.0", u != null ? u.Version : null, "вышла 1.2.0 — новее 1.1.0");
            Eq("https://github.com/owner/weather/releases/tag/v1.2.0", u.Url, "ссылка на страницу релиза");
            Check(Updates.Newer(rel, "1.2.0") == null, "та же версия — не новее");
            Check(Updates.Newer(rel, "1.10.0") == null, "1.10 новее 1.2 (сравнение чисел, а не строк)");
            Check(Updates.Newer("{\"tag_name\":\"latest\"}", "1.1.0") == null, "непонятный тег — молчим");
            Check(Updates.Newer("{\"message\":\"Not Found\"}", "1.1.0") == null, "релизов нет");
            Check(Updates.LatestUrl("owner/weather") == "https://api.github.com/repos/owner/weather/releases/latest", "адрес API");

            L.Use("en");
            try
            {
                using (WeatherForm f = new WeatherForm(TempFile()))
                {
                    f.ShowUpdate(u);
                    Eq("Version 1.2.0 is available — download…", f.ContextMenuStrip.Items[0].Text, "без архива в релизе — только страница");
                }
                string withAssets = "{\"tag_name\":\"v1.3.0\",\"html_url\":\"https://x/r\",\"assets\":[" +
                    "{\"name\":\"WeatherWidget-1.3.0.zip\",\"browser_download_url\":\"https://x/z.zip\"}," +
                    "{\"name\":\"WeatherWidget-1.3.0.zip.sha256\",\"browser_download_url\":\"https://x/z.sha256\"}," +
                    "{\"name\":\"WeatherWidget-1.3.0.zip.sig\",\"browser_download_url\":\"https://x/z.sig\"}]}";
                UpdateInfo a = Updates.Newer(withAssets, "1.2.0");
                Check(a != null && a.CanInstall && a.ZipUrl == "https://x/z.zip" && a.SigUrl == "https://x/z.sig", "ссылки на архив и подпись");
                using (WeatherForm f = new WeatherForm(TempFile()))
                {
                    f.ShowUpdate(a);
                    Eq("Update to version 1.3.0", f.ContextMenuStrip.Items[0].Text, "обновить из меню");
                }
                Check(!Updates.Newer(withAssets.Replace(".sig\"", ".txt\""), "1.2.0").CanInstall, "без подписи (только сумма) — не ставить");
            }
            finally { L.Use("ru"); }
        }

        // Тестовый ключ подписи релизов (настоящий закрытый ключ есть только у автора)
        static readonly System.Security.Cryptography.RSACryptoServiceProvider TestKey = new System.Security.Cryptography.RSACryptoServiceProvider(2048);
        static string Sign(byte[] data) { return Convert.ToBase64String(TestKey.SignData(data, "SHA256")); }

        // Установка обновления: проверка архива и подмена exe (на копиях во временной папке)
        static void UpdateInstall()
        {
            byte[] exe = File.ReadAllBytes(typeof(Updates).Assembly.Location);   // настоящий bin\WeatherWidget.exe
            byte[] zip;
            using (MemoryStream m = new MemoryStream())
            {
                using (System.IO.Compression.ZipArchive z = new System.IO.Compression.ZipArchive(m, System.IO.Compression.ZipArchiveMode.Create, true))
                {
                    using (Stream s = z.CreateEntry("README.txt").Open()) s.WriteByte(65);
                    using (Stream s = z.CreateEntry("WeatherWidget.exe").Open()) s.Write(exe, 0, exe.Length);
                }
                zip = m.ToArray();
            }
            string pub = TestKey.ToXmlString(false);
            byte[] got = Updates.ExtractExe(zip, Sign(zip) + "\n", pub);
            Eq(exe.Length, got.Length, "exe из архива");
            bool bad = false;
            using (System.Security.Cryptography.RSACryptoServiceProvider other = new System.Security.Cryptography.RSACryptoServiceProvider(2048))
                try { Updates.ExtractExe(zip, Convert.ToBase64String(other.SignData(zip, "SHA256")), pub); } catch (InvalidDataException) { bad = true; }
            Check(bad, "подпись чужим ключом — отказ");
            bad = false;
            byte[] tampered = (byte[])zip.Clone();
            tampered[tampered.Length / 2] ^= 1;
            try { Updates.ExtractExe(tampered, Sign(zip), pub); } catch (InvalidDataException) { bad = true; }
            Check(bad, "архив подменён после подписи — отказ");
            bad = false;
            try { Updates.ExtractExe(zip, "", pub); } catch (InvalidDataException) { bad = true; }
            Check(bad, "пустая подпись — отказ");
            bad = false;
            try { Updates.ExtractExe(zip, "не base64!", pub); } catch (InvalidDataException) { bad = true; }
            Check(bad, "мусор вместо подписи — отказ");
            bad = false;
            try { Updates.ExtractExe(zip, Sign(zip), Updates.PublicKey); } catch (InvalidDataException) { bad = true; }
            Check(bad, "настоящий ключ виджета не принимает тестовую подпись");

            string dir = Path.GetDirectoryName(TempFile());
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "WeatherWidget.exe");
            File.WriteAllText(path, "старая версия");

            bad = false;
            try { Updates.Install(path, exe, "9.9.0"); } catch (InvalidDataException) { bad = true; }
            Check(bad && File.ReadAllText(path) == "старая версия", "не та версия — exe не тронут");
            bad = false;
            try { Updates.Install(path, new byte[] { 1, 2, 3 }, WeatherWidget.Program.Version); } catch (Exception) { bad = true; }
            Check(bad && File.ReadAllText(path) == "старая версия", "не программа — exe не тронут");
            Check(!File.Exists(path + ".new"), "временный файл убран");

            Updates.Install(path, exe, WeatherWidget.Program.Version);
            Eq(exe.Length, (int)new FileInfo(path).Length, "новый exe на месте");
            string old = Path.Combine(dir, "WeatherWidget.old.exe");
            Eq("старая версия", File.ReadAllText(old), "прежний — рядом до перезапуска");
            Updates.Install(path, exe, WeatherWidget.Program.Version);   // второе обновление подряд — прошлый .old не мешает
            Updates.CleanUp(path);
            Check(!File.Exists(old) && File.Exists(path), "после перезапуска прежний удалён");
            Directory.Delete(dir, true);
        }

        static void Transparency()
        {
            string path = TempFile();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "city=Омск\ncountry=Россия\nlat=54.9885\nlon=73.3242\ntransparency=50\n", Encoding.UTF8);
            using (WeatherForm f = new WeatherForm(path))
            {
                Eq(50, f.BgTransparency, "загружается из настроек");
                WeatherData d = OpenMeteo.ParseForecast(Omsk, Fixture("forecast.json"));
                using (Bitmap b = f.RenderPreview(d, false, 0))
                {
                    int bgA = b.GetPixel(14, 240).A;   // пустой фон у нижнего левого угла
                    Check(bgA > 110 && bgA < 145, "при 50% фон полупрозрачный (альфа " + bgA + ")");
                    int textA = 0;   // самый непрозрачный пиксель в цифрах температуры
                    for (int x = 60; x < 180; x++) for (int y = 145; y < 190; y++) textA = Math.Max(textA, b.GetPixel(x, y).A);
                    Eq(255, textA, "текст температуры непрозрачный");
                }
                f.BgTransparency = 200;
                Eq(WeatherForm.MaxTransparency, f.BgTransparency, "не больше максимума");
                using (Bitmap b = f.RenderPreview(d, false, 0))
                    Eq(1, (int)b.GetPixel(14, 240).A, "при 100% фон невидим, но ловит клики");
                f.BgTransparency = -5;
                Eq(0, f.BgTransparency, "не меньше нуля");
                using (Bitmap b = f.RenderPreview(d, false, 0))
                    Eq(255, (int)b.GetPixel(14, 240).A, "при 0% фон непрозрачный");
                f.BgTransparency = 30;
                f.SaveSettings();
                using (OpacityPanel p = new OpacityPanel(f))
                using (Bitmap b = p.RenderPreview())
                    Check(b.GetPixel(b.Width / 2, b.Height / 2).A > 200, "панель с ползунком рисуется");
            }
            Eq(30, Settings.Load(path).Transparency.GetValueOrDefault(-1), "сохраняется в настройки");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        static void SettingsBroken()
        {
            Settings none = Settings.Load(TempFile());
            Check(none.Home == null && !none.Position.HasValue && !none.Dynamic, "нет файла — значения по умолчанию");

            string path = TempFile();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "мусор\nlat=abc\nx=12\nfav=a|b|c\nscale=много\ncity=Неизвестный\n", Encoding.UTF8);
            Settings l = Settings.Load(path);
            Check(l.Home == null, "город без координат и не из списка — не задан");
            Check(!l.Position.HasValue, "только x без y — положение не задано");
            Check(!l.Scale.HasValue, "неверный масштаб пропущен");
            Eq(0, l.Custom.Count, "неполная запись своего города пропущена");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        // ---------- поиск, расписание, обновления ----------

        static void CitySearchFind()
        {
            Eq("ru", CitySearch.QueryLang("Сидней", "en"), "кириллица — ищем по-русски");
            Eq("en", CitySearch.QueryLang("Berlin", "en"), "латиница — на языке интерфейса");
            Eq("ru", CitySearch.QueryLang("Berlin", "ru"), "латиница при русском интерфейсе");

            string asked = null;
            List<GeoResult> r = CitySearch.Find("  Берлин ", "ru", delegate(string url) { asked = url; return Fixture("search.json"); });
            Check(asked != null && asked.Contains("language=ru") && asked.EndsWith("name=" + Uri.EscapeDataString("Берлин")), "запрос без пробелов по краям, по-русски");
            // порядок с подсказками проверяет Typos; здесь — что ответ сервера попал в результат
            Check(r != null && r.Exists(g => g.Label == "Берлин, Германия" && g.Typos == 0), "ответ сервера");

            Func<string, string> offline = delegate(string url) { throw new System.Net.WebException("нет связи"); };
            r = CitySearch.Find("Londn", "ru", offline);
            Check(r != null && r.Count > 0 && r[0].City.Name == "Лондон" && r[0].Typos > 0, "без связи — подсказки при опечатках");
            Check(CitySearch.Find("Ыыыыыщщщ", "ru", offline) == null, "без связи и без подсказок — null («Нет связи»)");
            r = CitySearch.Find("Ыыыыыщщщ", "ru", delegate(string url) { return Fixture("search-empty.json"); });
            Check(r != null && r.Count == 0, "сервер ничего не нашёл — пустой список («Ничего не найдено»)");
        }

        // Ждать, прокачивая сообщения (таймеры WinForms срабатывают только так), пока cond не станет true
        static bool PumpUntil(Func<bool> cond, int ms)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            while (!cond())
            {
                if (DateTime.UtcNow > end) return false;
                System.Windows.Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(5);
            }
            return true;
        }

        static void Schedule()
        {
            int refreshes = 0, cities = 0, networks = 0;
            Action<System.Windows.Forms.MethodInvoker> now = delegate(System.Windows.Forms.MethodInvoker m) { m(); };
            using (RefreshSchedule s = new RefreshSchedule(now, delegate { refreshes++; }, delegate { cities++; }, delegate { networks++; },
                60000, 60, 80))
            {
                s.RetryLater(true);
                Check(PumpUntil(delegate { return refreshes == 1; }, 2000), "нет связи — повтор через интервал");
                PumpUntil(delegate { return false; }, 300);
                Eq(1, refreshes, "повтор — один раз, а не каждые 80 мс");

                s.RetryLater(true);
                s.RetryLater(false);
                PumpUntil(delegate { return false; }, 300);
                Eq(1, refreshes, "данные пришли — повтор отменён");

                s.StartDynamic();
                Check(PumpUntil(delegate { return cities >= 2; }, 2000), "«динамическая погода» — город за городом");
                s.StopDynamic();
                int stopped = cities;
                PumpUntil(delegate { return false; }, 300);
                Eq(stopped, cities, "выключили — города больше не меняются");

                s.Resumed();
                Eq(2, refreshes, "проснулся — обновить сразу");
                s.NetworkChanged(false);
                Eq(0, networks, "сеть пропала — ничего не делать");
                s.NetworkChanged(true);
                Eq(1, networks, "сеть вернулась");

                s.RetryLater(true);
                s.StartDynamic();
                s.Dispose();
                Check(s.Disposed, "освобождён");
                PumpUntil(delegate { return false; }, 300);
                Check(refreshes == 2 && cities == stopped, "после Dispose таймеры не срабатывают");
                s.Resumed();
                s.NetworkChanged(true);
                Check(refreshes == 2 && networks == 1, "и события Windows — тоже");
            }

            int ticks = 0;
            using (RefreshSchedule s = new RefreshSchedule(now, delegate { ticks++; }, delegate { }, delegate { }, 60, 60000, 60000))
                Check(PumpUntil(delegate { return ticks >= 2; }, 2000), "плановое обновление — по таймеру");
        }

        static void Updater()
        {
            string dir = Path.GetDirectoryName(TempFile());
            Directory.CreateDirectory(dir);
            string log = Path.Combine(dir, "error.log");
            string exePath = Path.Combine(dir, "WeatherWidget.exe");
            File.WriteAllText(exePath, "старая версия");
            byte[] exe = File.ReadAllBytes(typeof(Updates).Assembly.Location);
            byte[] zip;
            using (MemoryStream m = new MemoryStream())
            {
                using (System.IO.Compression.ZipArchive z = new System.IO.Compression.ZipArchive(m, System.IO.Compression.ZipArchiveMode.Create, true))
                using (Stream st = z.CreateEntry("WeatherWidget.exe").Open()) st.Write(exe, 0, exe.Length);
                zip = m.ToArray();
            }
            string sig = Sign(zip);

            string release = "{\"tag_name\":\"v99.0.0\",\"html_url\":\"https://x/r\",\"assets\":[" +
                "{\"name\":\"WeatherWidget-99.0.0.zip\",\"browser_download_url\":\"https://x/z.zip\"}," +
                "{\"name\":\"WeatherWidget-99.0.0.zip.sig\",\"browser_download_url\":\"https://x/z.sig\"}]}";
            bool online = true;
            int changed = 0, restarts = 0;
            bool restartFails = false;
            List<string> asked = new List<string>(), opened = new List<string>();
            // ответы из фоновых потоков — сразу, но по одному (как в потоке окна)
            Action<System.Windows.Forms.MethodInvoker> now = delegate(System.Windows.Forms.MethodInvoker m) { lock (asked) m(); };
            ErrorLog.Reset();
            using (AppUpdater u = new AppUpdater(now, delegate { changed++; },
                delegate { if (restartFails) throw new System.ComponentModel.Win32Exception("антивирус не дал запустить"); restarts++; }, log))
            {
                u.Download = delegate(string url)
                {
                    if (!online) throw new System.Net.WebException("нет связи");
                    return url.EndsWith(".sig") ? sig : release;
                };
                u.DownloadBytes = delegate(string url) { return zip; };
                u.ExePath = exePath;
                u.PublicKey = TestKey.ToXmlString(false);
                u.Ask = delegate(string text, string caption, System.Windows.Forms.MessageBoxButtons b, System.Windows.Forms.MessageBoxIcon i)
                {
                    asked.Add(text);
                    return System.Windows.Forms.DialogResult.No;
                };
                u.Open = delegate(string url) { opened.Add(url); };

                u.Check(false);
                Check(PumpUntil(delegate { lock (asked) return u.Available != null; }, 3000), "новая версия найдена");
                Eq("99.0.0", u.Available != null ? u.Available.Version : null, "номер версии");
                Eq(1, changed, "пункт меню перестроен");
                Eq(0, asked.Count, "автоматическая проверка ничего не спрашивает");
                u.Show(u.Available);
                Eq(1, changed, "та же версия — меню не перестраивается");

                u.Check(true);
                Check(PumpUntil(delegate { lock (asked) return asked.Count == 1; }, 3000) && asked[0].Contains("99.0.0"), "из меню — предложить обновиться");

                online = false;
                u.Check(true);
                Check(PumpUntil(delegate { lock (asked) return asked.Count == 2; }, 3000) && asked[1].Contains("GitHub"), "без связи — сказать об этом");
                Check(File.Exists(log) && File.ReadAllText(log).Contains("GitHub, проверка обновлений: WebException: нет связи"), "сбой проверки — в журнале");

                // установка: та же версия, что у этой сборки, иначе Updates.Install откажется
                online = true;
                UpdateInfo same = new UpdateInfo();
                same.Version = WeatherWidget.Program.Version;
                same.ZipUrl = "https://x/z.zip";
                same.SigUrl = "https://x/z.sig";
                same.Url = "https://x/r";
                u.Install(same);
                Check(PumpUntil(delegate { lock (asked) return restarts == 1; }, 5000), "установлено — перезапуск");
                Eq(exe.Length, (int)new FileInfo(exePath).Length, "новый exe на месте");
                Check(!u.Installing, "загрузка закончилась");

                // подпись не сходится — exe не трогаем, предлагаем скачать вручную
                File.WriteAllText(exePath, "старая версия");
                sig = Sign(new byte[] { 1, 2, 3 });
                int before = asked.Count;
                u.Install(same);
                Check(PumpUntil(delegate { lock (asked) return asked.Count == before + 1; }, 5000) && asked[before].Contains("Не удалось обновиться"), "сбой установки — сообщение");
                Eq("старая версия", File.ReadAllText(exePath), "exe не тронут");
                Eq(1, restarts, "без перезапуска");
                Check(File.ReadAllText(log).Contains("InvalidDataException"), "причина — в журнале");

                // exe подменён, но перезапуск сорвался — сказать, что версия стоит, а не «скачайте вручную»
                sig = Sign(zip);
                restartFails = true;
                before = asked.Count;
                int opens = opened.Count;
                u.Show(same);
                u.Install(same);
                Check(PumpUntil(delegate { lock (asked) return asked.Count == before + 1; }, 5000) && asked[before].Contains("установлена"), "перезапуск сорвался — версия установлена");
                Eq(exe.Length, (int)new FileInfo(exePath).Length, "новый exe на месте");
                Eq(opens, opened.Count, "страницу релиза не открываем");
                Check(u.Available == null, "пункт «Обновить» убран");
            }
            ErrorLog.Reset();
            Directory.Delete(dir, true);
        }

        static void FormDisposesSchedule()
        {
            string path = TempFile();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            RefreshSchedule s;
            using (WeatherForm f = new WeatherForm(path))
            {
                s = f.Schedule;
                Check(f.Animating, "анимация идёт");
                f.SetLocked(true);
                Check(!f.Animating, "экран заблокирован — анимация на паузе");
                f.SetLocked(false);
                Check(f.Animating, "экран разблокирован — анимация снова идёт");
            }
            Check(s != null && s.Disposed, "окно освободили, не закрывая, — расписание тоже");
            Directory.Delete(Path.GetDirectoryName(path), true);
        }
    }
}
