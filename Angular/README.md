# Trip Planner — вебклієнт Angular

Вебклієнт дає змогу планувати подорожі, працювати з маршрутами та точками, переглядати їх на карті й керувати учасниками, документами, бронюваннями та коментарями відповідно до прав облікового запису.

## Вимоги до локального запуску

- Node.js `24.15.0` і npm `11.12.1` — версії для відтворення локального запуску.
- [Trip Planner Web API та налаштування Auth0](../README.md#запуск-і-міграції).
- Клієнт Auth0 типу Single Page Application. Для локальної розробки додайте адресу `http://localhost:4200` до дозволених адрес повернення, виходу та вебджерел. Публічні параметри клієнта зберігаються в [auth.config.ts](src/app/core/auth/auth.config.ts).

## Запуск у Windows

У першому PowerShell із кореня репозиторію запустіть Web API.

```powershell
dotnet run --project .\Web_API\Web_API.csproj --launch-profile https
```

У другому PowerShell із кореня репозиторію запустіть Angular.

```powershell
Set-Location .\Angular
npm.cmd ci
npm.cmd start
```

Відкрийте [Trip Planner](http://localhost:4200/). Для локального запуску [proxy.conf.json](proxy.conf.json) пересилає запити `/api/**` до `https://localhost:7198`. У розгорнутому середовищі маршрут `/api` має передаватися до Web API конфігурацією сервера розгортання.

## Збірка й тести

Виконуйте команди з каталогу `Angular`.

```powershell
npm.cmd run build
npm.cmd test -- --watch=false
```

Команда збірки записує артефакти в `dist/`. Модульні тести виконуються через Vitest. Сценарії лабораторної №4 для дозволів, форми точки та HTTP-сервісу містяться в [src/tests/lab-4](src/tests/lab-4).
