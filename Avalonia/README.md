# Trip Planner для Windows

Настільний клієнт Trip Planner розроблено за архітектурою MVVM. Він працює зі спільним Web API й підтримує маршрути, подорожі, інтерактивну карту, учасників, документи, бронювання та коментарі.

## Вимоги

- Windows і .NET 10 SDK. Лабораторну перевірено з SDK `10.0.405`. Цільова платформа проєкту — `net10.0`.
- [Web API, база даних і конфігурація Auth0](../README.md#запуск-і-міграції).
- Застосунок Auth0 типу Native з увімкненим потоком Device Code. Використовуйте ідентифікатор клієнта цього застосунку.

## Запуск

Відкрийте два термінали PowerShell у корені репозиторію. У першому терміналі запустіть API.

```powershell
dotnet run --project .\Web_API\Web_API.csproj --launch-profile https
```

У другому терміналі задайте налаштування свого тенанта Auth0 і запустіть Avalonia.

```powershell
$env:TRIPPLANNER_AUTH0_CLIENT_ID = '<ідентифікатор клієнта Auth0 Native>'
$env:TRIPPLANNER_AUTH0_DOMAIN = 'your-tenant.auth0.com'
$env:TRIPPLANNER_AUTH0_AUDIENCE = 'https://trip-planner-api'
$env:TRIPPLANNER_API_URL = 'https://localhost:7198/api/'
dotnet run --project .\Avalonia\TripPlanner.Avalonia.csproj
```

Якщо вже створено профіль `Avalonia Local` у локальному файлі `Avalonia/Properties/launchSettings.json`, використайте `dotnet run --project .\Avalonia\TripPlanner.Avalonia.csproj --launch-profile "Avalonia Local"`. Git ігнорує цей файл.

| Змінна | Значення для локального запуску |
| --- | --- |
| `TRIPPLANNER_AUTH0_CLIENT_ID` | Ідентифікатор клієнта Auth0 Native з увімкненим потоком Device Code |
| `TRIPPLANNER_AUTH0_DOMAIN` | Домен тенанта Auth0 без протоколу |
| `TRIPPLANNER_AUTH0_AUDIENCE` | `https://trip-planner-api` |
| `TRIPPLANNER_API_URL` | `https://localhost:7198/api/` |
| `TRIPPLANNER_WEB_URL` | Адреса Angular для скопійованих посилань. Типово `http://localhost:4200/` |

Натисніть **Увійти через Auth0** і завершіть вхід у браузері. Ім’я та електронну адресу для меню профілю застосунок отримує від Auth0 через `/userinfo`. Web API перевіряє дозволи з токена, роль учасника та право власності. Для запису даних обліковий запис Auth0 має бути зіставлений із користувачем у БД.

## Карта і маршрути

OpenStreetMap показує точки з координатами. Дія «Розрахувати шлях дорогами» обробляє всі ділянки маршруту та бере спосіб пересування з подій. Коли його не вказано, короткі ділянки до 5 км вважаються пішими, довші — автомобільними. Пішохідні й автомобільні ділянки запитуються через BRouter з резервним переходом до OSRM. Перельоти, залізничні та інші ділянки з орієнтовною геометрією позначено пунктиром. Для власних серверів OSRM можна задати адреси в `TRIPPLANNER_OSRM_CAR_URL` і `TRIPPLANNER_OSRM_FOOT_URL`.

## Архітектура та пакети

Представлення AXAML розташовані в `Views` і `Controls`, стан і команди — у `ViewModels`. `Services` містить клієнт API, вхід, діалоги й служби карти. `Mapping/RouteMapper.cs` задає зіставлення DTO з моделлю редагування та запитом на оновлення, а `Composition/WorkspaceComposition.cs` реєструє залежності.

| Пакети | Версія |
| --- | --- |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent2, Avalonia.Fonts.Inter | `12.2.1` |
| AvaloniaUI.DiagnosticsSupport | `2.2.3` |
| CommunityToolkit.Mvvm | `8.4.2` |
| Microsoft.Extensions.DependencyInjection | `10.0.16` |
| Riok.Mapperly | `4.3.1` |
| Microsoft.NET.Test.Sdk | `17.14.1` |
| xunit | `2.9.3` |
| xunit.runner.visualstudio | `3.1.4` |

## Тести

Тести ViewModel використовують підставні залежності й запускаються без відкриття вікна, Web API та входу через Auth0. Виконуйте команди з кореня репозиторію.

```powershell
# Усі тести Avalonia
dotnet test .\Avalonia\Tests\TripPlanner.Avalonia.Tests.csproj -c Debug
# Три тести пункту 16
dotnet test .\Avalonia\Tests\TripPlanner.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~RoutePointCommandTests"
```
