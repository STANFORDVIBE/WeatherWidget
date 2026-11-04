@echo off
rem Builds, tests and packs a release: dist\WeatherWidget-<version>.zip (exe + README.txt)
rem After CI publishes it, sign it: powershell -File tools\sign-release.ps1 <version>
rem Usage: tools\make-release.bat 1.0.0   (the version must match Program.Version)
setlocal
cd /d "%~dp0.."
if "%~1"=="" (
    echo Usage: tools\make-release.bat ^<version^>
    exit /b 1
)
findstr /c:"Version = \"%~1\"" src\Program.cs >nul || (
    echo ERROR: src\Program.cs has a different version than %~1
    exit /b 1
)

call "%~dp0..\test.bat"
if errorlevel 1 exit /b 1

if not exist dist mkdir dist
set "OUT=dist\WeatherWidget-%~1.zip"
if exist "%OUT%" del "%OUT%"
set "STAGE=%TEMP%\WeatherWidget-release-%RANDOM%"
mkdir "%STAGE%"
copy /y bin\WeatherWidget.exe "%STAGE%\" >nul
copy /y tools\release-readme.txt "%STAGE%\README.txt" >nul
powershell -NoProfile -Command "Compress-Archive -Path '%STAGE%\*' -DestinationPath '%OUT%'"
set "ERR=%ERRORLEVEL%"
rmdir /s /q "%STAGE%"
if not "%ERR%"=="0" exit /b 1
echo OK: %OUT%
