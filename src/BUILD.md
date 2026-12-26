# Состав проекта

LiveDPI использует .NET Framework 4.8, Windows Forms и локальный интерфейс WebView2. HTML, CSS, JS, флаги, текстуры и сценарий DNS.ps1 встраиваются в EXE при сборке. Приложение не загружает пользовательский интерфейс из интернета.

## Сборка для Windows x64

Потребуются PowerShell 7, .NET Framework 4.8 и WebView2 Runtime. Скачайте [официальный ZIP 3.2.0](https://github.com/komokskill/LiveDPI/releases/tag/v3.2.0), сверьте SHA-256 и распакуйте папку LiveDPI-3.2 рядом с корнем репозитория. В корне репозитория выполните команды ниже.

~~~powershell
Copy-Item -LiteralPath ..\LiveDPI-3.2\core -Destination . -Recurse
& .\src\build.ps1 -FromRelease ..\LiveDPI-3.2\LiveDPI.exe
~~~

Готовые VPN-ядра и TG WS находятся в папке core. Параметр -FromRelease копирует ресурс трёх публичных серверов в локальный файл presets.bundle. Этот файл исключён из Git. Сборка встраивает его в EXE. При последующих сборках достаточно выполнить команду без -FromRelease. Для этого шага используйте только проверенный официальный EXE.

Профили общие для всех пользователей. Клиент содержит данные для расшифровки ресурса. Личные профили хранятся отдельно под защитой DPAPI. Не добавляйте приватные ключи и файлы из ProgramData в дистрибутив.

## Проверка

~~~powershell
& .\src\build.ps1 -Test
.\Check.exe
.\Check.exe preview
~~~

Первый запуск проверяет перенос настроек, работу счётчика, смену месяца, импорт VLESS, конфигурации ядер и обработку 30 профилей. Тест использует временный файл hosts и локальные TCP-соединения. Вторая команда сохраняет изображения экранов WebView2 в preview. Значения на демонстрационных экранах теста и уведомлений заданы в preview.js.

При подготовке выпуска все три встроенных сервера вернули HTTP 204 для HTTPS-запроса через локальный SOCKS с каждым из двух ядер. Проверка не затрагивала системную маршрутизацию. Полный режим TUN, работу драйвера WinDivert, изменение системных DNS и hosts и запуск на другом ПК в этой проверке не тестировали.

## Компоненты

- Текстуры поверхности и отражений из [примеров three.js](https://github.com/mrdoob/three.js/tree/dev/examples/textures/planets). Облачность из [WebGL Earth](https://github.com/turban/webgl-earth/tree/master/images), файл fair_clouds_4k.png. Сфера с аналитическим пересечением луча, вращение, атмосферное рассеяние, блики и отдельный слой облаков реализованы в scene.js.
- Системная регистрация DNS over HTTPS описана в [документации Microsoft](https://learn.microsoft.com/en-us/windows-server/networking/dns/doh-client-support).

- [flag-icons 7.10.0](https://www.npmjs.com/package/flag-icons/v/7.10.0) для локальных флагов в flags.json. Лицензия в licenses/flag-icons.txt.

- [LiveDPI](https://github.com/komokskill/LiveDPI) версии 2.0.1 использован как описание исходного проекта. Лицензия проекта находится в LICENSE.
- [EscRBPicture](https://github.com/komokskill/esc-rb-picture) из ревизии b13c629. Логика работы с hosts перенесена в Tools.cs.
- Комплект zxczapret из [zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube) 2.0.0. Включает 30 BAT, списки, Lua, winws2, Cygwin и WinDivert. Справочные проекты [zapret2](https://github.com/bol-van/zapret2) и [WinDivert](https://github.com/basil00/WinDivert).
- [Microsoft.Web.WebView2 1.0.4443.33](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4443.33). Используются Core и WinForms из lib/net462, а также WebView2Loader.dll для win-x64.
- [sing-box 1.14.11](https://github.com/SagerNet/sing-box/releases/tag/v1.14.11) для windows-amd64. Для данных конфигураций используется sing-box.exe.
- [Xray 26.12.22](https://github.com/XTLS/Xray-core/releases/tag/v26.12.22) для Windows x64. Используются xray.exe и wintun.dll.
- [Flowseal TG WS Proxy 1.12.0](https://github.com/Flowseal/tg-ws-proxy/releases/tag/v1.12.0). Локальный запуск производится через tgmain.py, который передаёт ключ из стандартного ввода функции main внутри процесса.

## Пересборка TG WS

Версия для Windows x64 собрана на Python 3.14.11. В отдельной рабочей папке с копией src выполните команды ниже. Папку dist\TgWs целиком разместите в core\TgWs.

~~~powershell
python -m venv tgbuild
.\tgbuild\Scripts\python.exe -m pip install -r .\src\tg-requirements.txt
.\tgbuild\Scripts\python.exe -m PyInstaller --paths .\src --collect-all certifi --name TgWs --onedir .\src\tgmain.py
~~~
