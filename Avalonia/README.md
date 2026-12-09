# Trip Planner для Windows

Клієнт Avalonia працює на .NET 10. Для локального запуску з кореня репозиторію відкрийте два термінали PowerShell.

```powershell
dotnet run --project .\Web_API\Web_API.csproj --launch-profile https
dotnet run --project .\Avalonia\TripPlanner.Avalonia.csproj --launch-profile "Avalonia Local"
```

Профіль `Avalonia Local` зберігається в локальному файлі `Properties/launchSettings.json`. Якщо профілю немає, задайте змінні середовища й запустіть Avalonia без параметра `--launch-profile`.

| Змінна | Значення для локального запуску |
| --- | --- |
| `TRIPPLANNER_AUTH0_CLIENT_ID` | Client ID Native-застосунку Auth0 з увімкненим Device Code |
| `TRIPPLANNER_AUTH0_DOMAIN` | Домен тенанта Auth0 без протоколу |
| `TRIPPLANNER_AUTH0_AUDIENCE` | `https://trip-planner-api` |
| `TRIPPLANNER_API_URL` | `https://localhost:7198/api/` |
| `TRIPPLANNER_WEB_URL` | Адреса Angular для скопійованих посилань. Типово `http://localhost:4200/` |

Вхід у браузері відкриває робочий простір у Avalonia. Ім’я та адресу для меню профілю застосунок отримує від Auth0 через `/userinfo`. Дозволи облікового запису, роль учасника та право власності визначає Web API. Для запису даних Auth0-акаунт має бути зіставлений із користувачем у БД.

## Карта і маршрути

OpenStreetMap показує точки з координатами. Дія «Розрахувати шлях дорогами» обробляє всі ділянки маршруту та бере спосіб пересування з подій. Коли його не вказано, короткі ділянки до 5 км вважаються пішими, довші — автомобільними. Пішохідні й автомобільні ділянки запитуються через BRouter з резервним переходом до OSRM. Перельоти, залізничні та інші ділянки з орієнтовною геометрією позначено пунктиром. Для власних серверів OSRM можна задати адреси в `TRIPPLANNER_OSRM_CAR_URL` і `TRIPPLANNER_OSRM_FOOT_URL`.

```powershell
dotnet test .\Avalonia\Tests\TripPlanner.Avalonia.Tests.csproj
```
