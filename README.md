# Плеер IT Workload для Windows

Музыка Windows в шапке IT Workload V2: обложка, исполнитель, название, прогресс и управление воспроизведением через Windows GSMTC API.

## Установка

Windows 10 2004 (build 19041) или новее / Windows 11, x64. Права администратора и отдельная установка .NET не нужны.

Скачайте **ITWorkload-Player-Setup.exe** из [последнего выпуска](https://github.com/YaVirys/IT-Workload-Player/releases/latest), откройте файл и нажмите «Установить».

PowerShell: скачать установщик на рабочий стол и проверить SHA-256:

```powershell
$f = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ITWorkload-Player-Setup.exe'; Invoke-WebRequest -UseBasicParsing 'https://github.com/YaVirys/IT-Workload-Player/releases/download/v2.0.1/ITWorkload-Player-Setup.exe' -OutFile $f; if ((Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ne 'DA4AECCEBD7460C91952E038252C445A03AE1AA18A9D611E595048DD56A8C77D') { throw 'SHA-256 mismatch' }
```

После выполнения команды откройте скачанный файл на рабочем столе.

1. Установите и откройте «Плеер IT Workload».
2. Проверьте адрес вашего сайта и нажмите **«Подключить сайт»**.
3. Разрешите браузеру доступ к этому устройству и включите музыку в приложении с системным управлением воспроизведением.

Клиент работает в фоне, поддерживает автозапуск. Удаляется через «Установленные приложения». Выпуск не имеет цифровой подписи издателя.

## Как работает

Интерфейс слушает только `127.0.0.1:17843`. Доступ ограничен выбранным HTTPS-origin и индивидуальным ключом. Настройки ключа защищены Windows DPAPI. При привязке ключ передаётся во фрагменте URL и не отправляется серверу сайта.

Репозиторий содержит только клиент плеера и установщик. Сервер, база и настройки IT Workload сюда не входят.

## Сборка

Требуются .NET 8 SDK и NSIS 3.11+.

```powershell
.\build-installer.ps1 -Compiler 'C:\tools\nsis\makensis.exe'
```

Установщик: `dist/ITWorkload-Player-Setup.exe`, автономный, включает .NET runtime.

Самопроверки без запуска сервиса и команд настоящему плееру:

```powershell
.\publish\ITWorkload.MediaAgent.exe --self-test
```


## Ограничения проверенного выпуска 2.0.1

Автономный пакет включает .NET 8.0.34. Поддержка .NET 8 завершилась 10.11.2026; требуется переход на поддерживаемую .NET 10 LTS. Сроки поддержки: https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core.

Установщик не подписан цифровой подписью издателя. SHA-256 подтверждает соответствие скачанного файла опубликованному пакету и не заменяет подпись издателя.
