# Подпись релиза личным ключом: виджет ставит обновление, только если подпись архива сходится
# с открытым ключом, зашитым в src\Data\Updates.cs. Ключ лежит только на этом компьютере, не в git и не на GitHub.
#
#   powershell -File tools\sign-release.ps1 1.3.5     — после того как CI выложил релиз v1.3.5:
#                                                       скачать архив, подписать, загрузить .sig в релиз
#   powershell -File tools\sign-release.ps1 -NewKey   — один раз: создать ключ и показать открытую часть
param([string]$Version, [switch]$NewKey)
$ErrorActionPreference = 'Stop'
$keyFile = Join-Path $env:USERPROFILE '.weatherwidget\release-key.xml'

if ($NewKey) {
    if (Test-Path $keyFile) { throw "Ключ уже есть: $keyFile" }
    New-Item -ItemType Directory -Force (Split-Path $keyFile) | Out-Null
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072
    [IO.File]::WriteAllText($keyFile, $rsa.ToXmlString($true))
    Write-Host "Ключ сохранён: $keyFile — сделай резервную копию, без него обновления не подписать."
    Write-Host "Открытый ключ для Updates.PublicKey:"
    Write-Host $rsa.ToXmlString($false)
    exit 0
}

if (-not $Version) { throw 'Укажи версию: tools\sign-release.ps1 1.3.5' }
if (-not (Test-Path $keyFile)) { throw "Нет ключа $keyFile" }
$zip = "WeatherWidget-$Version.zip"
$dir = Join-Path $env:TEMP "WeatherWidget-sign-$Version"
if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
New-Item -ItemType Directory $dir | Out-Null
try {
    gh release download "v$Version" -p $zip -D $dir
    if ($LASTEXITCODE -ne 0) { throw "Не удалось скачать $zip из релиза v$Version" }
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
    $rsa.FromXmlString([IO.File]::ReadAllText($keyFile))
    $sig = $rsa.SignData([IO.File]::ReadAllBytes((Join-Path $dir $zip)), 'SHA256')
    [IO.File]::WriteAllText((Join-Path $dir "$zip.sig"), [Convert]::ToBase64String($sig))
    gh release upload "v$Version" (Join-Path $dir "$zip.sig") --clobber
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось загрузить подпись' }
    Write-Host "OK: v$Version подписан"
}
finally { Remove-Item -Recurse -Force $dir }
