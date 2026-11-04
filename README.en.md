**English** · [Русский](README.md)

# Weather — a desktop widget for Windows

A lightweight weather widget with animation, "what to wear" advice and hourly and 3-day forecasts.
A single `.exe`, no installation, runs on any Windows 10/11.

![The widget in different weather](docs/preview.en.png)

## Installation

1. Download `WeatherWidget-<version>.zip` from the [latest release](../../releases/latest).
2. Unzip it anywhere and run `WeatherWidget.exe`.
3. Find your city in the search window.

The program isn't signed with a certificate, so Windows may show "Windows protected your PC" —
click **"More info" → "Run anyway"**.

## Features

- Animated weather: sun, clouds, rain, snow; moon and stars at night.
- Tooltip on the temperature: feels like, wind, humidity, what to wear, umbrella by forecast, sunrise, sunset, UV index.
- Hourly and 3-day forecast — the ⌄ button next to the time.
- Any city in the world, search forgives typos; up to 10 of your cities in the list.
- "Dynamic weather" — 100 world cities in rotation (double-click the card).
- Transparent background, 60–250% scale by dragging a corner, crisp at any display scale.
- Russian and English, °C or °F — switch in the menu without restarting.
- Shows the last data when offline; has a backup weather source and fallback Open-Meteo addresses
  in case the main one is blocked by your ISP.
- One-click updates from the menu; installs only versions signed by the author.
- Tray icon, start with Windows, fresh weather after sleep.

![Expanded forecast and tooltip](docs/forecast.en.png)

Controls: right-click — menu, click the city — choose a city, drag — move.
Settings live in `%APPDATA%\WeatherWidget\`, along with the error log `error.log`.

## Building

Only Windows with .NET Framework 4.x is needed (built into Windows 10/11).

```bat
build.bat                      :: build bin\WeatherWidget.exe
test.bat                       :: build and run the tests
tools\make-release.bat 1.0.0   :: build, test and pack dist\WeatherWidget-1.0.0.zip
```

## Data

Weather — [Open-Meteo](https://open-meteo.com), backup — [MET Norway](https://api.met.no),
city names — [GeoNames](https://www.geonames.org). All data is licensed under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

## License

[MIT](LICENSE)
