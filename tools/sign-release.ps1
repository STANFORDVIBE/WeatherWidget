# Подпись релиза личным ключом: виджет ставит обновление, только если подпись архива сходится
# с открытым ключом, зашитым в src\Data\Updates.cs. Ключ лежит только на этом компьютере, не в git и не на GitHub.
# Ключ хранится зашифрованным паролем (PBKDF2-SHA256 600 000 раундов + AES-256): украденный файл без пароля бесполезен.
#
#   powershell -File tools\sign-release.ps1 1.3.5     — после того как CI выложил релиз v1.3.5:
#                                                       скачать архив, подписать (спросит пароль), загрузить .sig в релиз
#   powershell -File tools\sign-release.ps1 -Protect  — зашифровать паролем ключ, который пока лежит открытым
#   powershell -File tools\sign-release.ps1 -NewKey   — один раз: создать ключ (под паролем) и показать открытую часть
param([string]$Version, [switch]$NewKey, [switch]$Protect,
      [string]$KeyFile = (Join-Path $env:USERPROFILE '.weatherwidget\release-key.xml'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$Rounds = 600000
# зашифрованный файл: WWK1 | соль 16 | IV 16 | шифротекст (XML ключа в UTF-8)

function Read-Password([string]$prompt) {
    $s = Read-Host -Prompt $prompt -AsSecureString
    $p = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)
    try { [Text.Encoding]::UTF8.GetBytes([Runtime.InteropServices.Marshal]::PtrToStringBSTR($p)) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($p) }
}

function New-Password {
    $a = Read-Password 'Придумай пароль для ключа (от 12 символов)'
    if ($a.Length -lt 12) { throw 'Пароль короче 12 символов' }
    $b = Read-Password 'Повтори пароль'
    if ([Convert]::ToBase64String($a) -ne [Convert]::ToBase64String($b)) { throw 'Пароли не совпали' }
    , $a
}

function Get-Aes([byte[]]$password, [byte[]]$salt, [byte[]]$iv) {
    $kdf = New-Object Security.Cryptography.Rfc2898DeriveBytes($password, $salt, $Rounds, [Security.Cryptography.HashAlgorithmName]::SHA256)
    $aes = [Security.Cryptography.Aes]::Create()
    $aes.Key = $kdf.GetBytes(32); $aes.IV = $iv
    $aes
}

function Protect-Key([byte[]]$plain, [byte[]]$password) {
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $salt = New-Object byte[] 16; $iv = New-Object byte[] 16
    $rng.GetBytes($salt); $rng.GetBytes($iv)
    $enc = (Get-Aes $password $salt $iv).CreateEncryptor().TransformFinalBlock($plain, 0, $plain.Length)
    , [byte[]]([Text.Encoding]::ASCII.GetBytes('WWK1') + $salt + $iv + $enc)
}

function Test-Encrypted([byte[]]$data) { $data.Length -gt 36 -and [Text.Encoding]::ASCII.GetString($data, 0, 4) -eq 'WWK1' }

function Unprotect-Key([byte[]]$data, [byte[]]$password) {
    try {
        $aes = Get-Aes $password ([byte[]]$data[4..19]) ([byte[]]$data[20..35])
        , $aes.CreateDecryptor().TransformFinalBlock($data, 36, $data.Length - 36)
    } catch { throw 'Неверный пароль' }
}

# RSA из XML ключа, если он подходит к Updates.PublicKey; иначе $null (заодно ловит неверный пароль)
function Get-MatchingRsa([byte[]]$plain) {
    $src = [IO.File]::ReadAllText((Join-Path $root 'src\Data\Updates.cs'))
    $m = [regex]::Match($src, 'PublicKey\s*=\s*"([^"]+)"')
    if (-not $m.Success) { throw 'Не нашёл Updates.PublicKey в src\Data\Updates.cs' }
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
    $rsa.PersistKeyInCsp = $false
    try { $rsa.FromXmlString([Text.Encoding]::UTF8.GetString($plain)) } catch { return $null }
    if ($rsa.PublicOnly -or $rsa.ToXmlString($false) -ne $m.Groups[1].Value) { return $null }
    $rsa
}

if ($NewKey) {
    if (Test-Path $KeyFile) { throw "Ключ уже есть: $KeyFile. Старые версии примут обновления только с ним — не перезаписываю." }
    $password = New-Password
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072
    $rsa.PersistKeyInCsp = $false  # не оставлять ключ в хранилище Windows
    New-Item -ItemType Directory -Force (Split-Path $KeyFile) | Out-Null
    [IO.File]::WriteAllBytes($KeyFile, (Protect-Key ([Text.Encoding]::UTF8.GetBytes($rsa.ToXmlString($true))) $password))
    Write-Host "Ключ (под паролем) сохранён: $KeyFile — сделай резервную копию, без него обновления не подписать."
    Write-Host "Открытый ключ для Updates.PublicKey:"
    Write-Host $rsa.ToXmlString($false)
    exit 0
}

if (-not (Test-Path $KeyFile)) { throw "Нет ключа $KeyFile" }
$data = [IO.File]::ReadAllBytes($KeyFile)

if ($Protect) {
    if (Test-Encrypted $data) { Write-Host 'Ключ уже под паролем.'; exit 0 }
    if ($null -eq (Get-MatchingRsa $data)) { throw 'Ключ не подходит к Updates.PublicKey — не трогаю.' }
    $password = New-Password
    $enc = Protect-Key $data $password
    $check = Unprotect-Key $enc $password  # проверка до замены, чтобы не остаться без ключа
    if ([Convert]::ToBase64String($check) -ne [Convert]::ToBase64String($data)) { throw 'Проверка шифрования не прошла — файл не тронут.' }
    [IO.File]::WriteAllBytes($KeyFile, $enc)  # поверх открытого — в корзину он не попадёт
    Write-Host "Ключ зашифрован паролем: $KeyFile"
    exit 0
}

if (-not $Version) { throw 'Укажи версию: tools\sign-release.ps1 1.3.5' }
if (-not (Test-Encrypted $data)) { throw 'Ключ лежит без пароля. Сначала: powershell -File tools\sign-release.ps1 -Protect' }
$plain = Unprotect-Key $data (Read-Password 'Пароль ключа подписи')
$rsa = Get-MatchingRsa $plain
[Array]::Clear($plain, 0, $plain.Length)
if ($null -eq $rsa) { throw 'Неверный пароль' }
$zip = "WeatherWidget-$Version.zip"
$dir = Join-Path $env:TEMP "WeatherWidget-sign-$Version"
if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
New-Item -ItemType Directory $dir | Out-Null
try {
    gh release download "v$Version" -p $zip -D $dir
    if ($LASTEXITCODE -ne 0) { throw "Не удалось скачать $zip из релиза v$Version" }
    $sig = $rsa.SignData([IO.File]::ReadAllBytes((Join-Path $dir $zip)), 'SHA256')
    [IO.File]::WriteAllText((Join-Path $dir "$zip.sig"), [Convert]::ToBase64String($sig))
    gh release upload "v$Version" (Join-Path $dir "$zip.sig") --clobber
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось загрузить подпись' }
    Write-Host "OK: v$Version подписан"
}
finally { Remove-Item -Recurse -Force $dir }
