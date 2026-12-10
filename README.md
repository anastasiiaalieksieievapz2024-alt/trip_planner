# Trip Planner

Trip Planner — планувальник маршрутів і подорожей з вебклієнтом Angular і настільним клієнтом Avalonia. Обидва клієнти працюють зі спільним Web API на ASP.NET Core і .NET 10. Дані зберігаються в SQL Server або LocalDB через EF Core, а вхід виконується через Auth0. Усі маршрути API, крім `GET /api/test/public`, вимагають автентифікації. У середовищі Development документація доступна без токена за `/scalar/v1` та `/openapi/v1.json`.

| Папка | Призначення |
| --- | --- |
| [Angular](Angular/README.md) | Вебінтерфейс для планування подорожей. |
| [Avalonia](Avalonia/README.md) | Настільний клієнт Windows для лабораторної №5. |
| [Ado_NET](Ado_NET) | Модель БД, міграції EF Core, демонстрації ADO.NET та LINQ. |
| [Web_API](Web_API) | API, запити Postman, інтеграційна перевірка та сценарій навантаження. |

## Настільний інтерфейс Avalonia

Клієнт підтримує перегляд і редагування маршрутів, точок і подорожей, роботу з картою, документами, бронюваннями, учасниками та коментарями. Доступні дії залежать від дозволів облікового запису й ролі в подорожі. На Windows проєкт перевірено з .NET SDK `10.0.405`. Для запуску підготуйте Web API та налаштуйте в Auth0 окремий клієнт типу Native з підтримкою потоку Device Code. Докладні кроки наведено в [README настільного клієнта](Avalonia/README.md).

Виконуйте команди з кореня репозиторію. Для запуску клієнта задайте змінні середовища з його README. Тести ViewModel запускаються без Auth0 і Web API.

```powershell
dotnet run --project .\Avalonia\TripPlanner.Avalonia.csproj
dotnet test .\Avalonia\Tests\TripPlanner.Avalonia.Tests.csproj -c Debug
```

## Вебінтерфейс і демо-подорожі

Запустіть `dotnet run --project .\Web_API\Web_API.csproj --launch-profile https`
з кореня репозиторію. У другому терміналі виконайте `npm.cmd ci` та `npm.cmd start`
з папки `Angular`. Відкрийте [Trip Planner](http://localhost:4200/).
Під час першого запуску API застосує міграції. Для довіри до локального
HTTPS-сертифіката один раз виконайте `dotnet dev-certs https --trust`.

Увійдіть як власник із дозволами `create:trips` і `create:routes`, прив’язаний до локального
користувача, і виберіть **Мої подорожі → Додати 10 демо-подорожей**. Імпорт додає
приватні подорожі до цього облікового запису. Повторний запуск пропускає наявні
демо-подорожі та відновлює видалені. Після імпорту можна змінювати подорожі, події,
бронювання, документи й учасників через інтерфейс.

Власник може запросити зареєстрованого користувача як **Participant** (перегляд і
редагування маршруту) або **Observer** (перегляд маршруту). Для перегляду
вкладених документів та підтверджень потрібні права власника або Participant.
Розрахунок пішохідних та автомобільних сегментів на карті звертається до OSRM
після натискання **Розрахувати шлях дорогами**.

## Запуск і міграції

```powershell
$env:Auth0__Domain = 'your-tenant.auth0.com'
$env:Auth0__Audience = 'https://trip-planner-api'
$env:ConnectionStrings__KpzDb = 'Server=(localdb)\MSSQLLocalDB;Database=KpzDb;Integrated Security=True;TrustServerCertificate=True'
dotnet build .\Web_API\Web_API.csproj
dotnet run --project .\Web_API\Web_API.csproj --launch-profile https
```

Web API й консольний проєкт застосовують міграції під час запуску. EF Core після успішного застосування кожної міграції автоматично додає її ID і версію EF до `dbo.__EFMigrationsHistory`. Для окремого запуску EF або створення наступної міграції виконайте команди з каталогу `Ado_NET`.

```powershell
dotnet tool restore
dotnet ef migrations list --context KpzDbContext
dotnet ef migrations has-pending-model-changes --context KpzDbContext
dotnet ef migrations script --idempotent --context KpzDbContext
dotnet ef database update --context KpzDbContext
# Для наступної зміни моделі
dotnet ef migrations add NextMigrationName --context KpzDbContext
```

```sql
SELECT MigrationId, ProductVersion
FROM dbo.__EFMigrationsHistory
ORDER BY MigrationId;
```

Міграція `IsolateTripRoutesAndAccess` використовує `Trips.OwnerId` для відновлення запису `Owner` і переносить решту наявних членств у `Participant`, зокрема колишні `Editor`, `Viewer` і `TripReader`. Це дає колишнім читачам із записом членства право редагувати маршрут. Перевірте ці членства в копії своєї бази перед оновленням робочої БД.

Міграція зберігає наявні ID поїздок, точок і коментарів. Для старих подорожей вона створює копію маршруту за потреби. Якщо в подорожі вже є `ItineraryItems`, API використовує саме їх. Наявні `RoutePoints` у старих копіях зберігаються у БД. Приватність старих подорожей зберігається за замовчуванням. Див. [міграцію](Ado_NET/Migrations/20261121045733_IsolateTripRoutesAndAccess.cs).

## Auth0 та облікові записи

1. У налаштуваннях API увімкніть **Enable RBAC** і **Add Permissions in the Access Token**. Ідентифікатор API має збігатися з `Auth0:Audience`. Токен для Trip Planner перевіряється за підписом, issuer, audience і строком дії. Політики приймають дозволи з `permissions` або `scope`. [Auth0 RBAC](https://developer.auth0.com/resources/code-samples/api/standard-library/basic-role-based-access-control)
2. Для трьох глобальних ролей у Auth0 призначте **TripReader** і **TripParticipant** вісім дозволів зі стовпця «Reader» нижче. **TripOwner** отримує той самий базовий набір і `create:trips`, `create:routes`. Існуючий токен зі старою роллю `TripCreator` також підходить, якщо має ці дозволи. Застосунок отримує дозволи з токена, а членство в конкретній подорожі бере з БД.
3. Зіставте кожен локальний рядок `dbo.Users` з **повним User ID** з Auth0 Dashboard. Збережіть його в `Auth0Subject`. Перевірка відповідає точному `sub` з access token. `GET /api/test/protected` повертає `userId` (Auth0 subject) і `plannerUserId` (внутрішній ID). Для читання відкритого ресурсу достатньо відповідного токена. Для створення ресурсів і коментарів потрібен зіставлений локальний акаунт.

Для наявного локального користувача виконайте параметризоване оновлення під обліковим записом адміністратора БД. Передайте параметри із власного перевіреного списку.

```sql
UPDATE dbo.Users
SET Auth0Subject = @FullAuth0Subject
WHERE UserId = @PlannerUserId AND Auth0Subject IS NULL;
```

Для нового локального облікового запису передайте повний `sub`, ім’я та контактний email. API автентифікує користувача через Auth0.

```sql
INSERT dbo.Users (FullName, Email, Auth0Subject, PasswordHash)
VALUES (@FullName, @Email, @FullAuth0Subject, N'Auth0-managed');
```

| Сценарій Postman | Глобальна роль Auth0 | Роль у тестовій подорожі |
| --- | --- | --- |
| `ownerToken` | TripOwner | Owner автоматично після створення |
| `participantToken` | TripParticipant | Participant після додавання власником |
| `readerToken` | TripReader | Reader відкритої подорожі |

Після створення подорожі API автоматично призначає автору `Owner`. У вкладці
**Учасники** власник додає зареєстрованого користувача за email і обирає
`Participant` або `Observer`. Там само власник може змінити цей рівень доступу.
Роль зберігається для пари «подорож і користувач». У різних подорожах можуть бути
різні власники, а один акаунт може бути `Owner` у своїй подорожі, `Participant`
у другій і `Observer` у третій.

### Матриця дозволів

«Так» для ресурсу означає, що він видимий користувачеві. Динамічні дозволи надаються в межах конкретного членства. Для створення шаблону або подорожі потрібен відповідний дозвіл Auth0. Шаблон може редагувати або видаляти його власник.

| Дозвіл | Reader | Owner | Participant | Джерело |
| --- | --- | --- | --- | --- |
| `read:routes` | Так | Так | Так | Auth0 і видимість |
| `create:routes` | | Так | | Auth0 |
| `update:routes` | | Так | Так | Членство, для шаблону власник шаблону |
| `delete:routes` | | Так | | Owner, для шаблону власник шаблону |
| `share:routes` | Так | Так | Так | Auth0 і видимість |
| `read:trips` | Так | Так | Так | Auth0 і видимість |
| `create:trips` | | Так | | Auth0 |
| `update:trips` | | Так | | Owner |
| `delete:trips` | | Так | | Owner |
| `create:itinerary` | | Так | Так | Членство |
| `read:itinerary` | Так | Так | Так | Auth0 і видимість |
| `update:itinerary` | | Так | Так | Членство |
| `delete:itinerary` | | Так | Так | Членство |
| `create:members` | | Так | | Owner |
| `read:members` | | Так | Так | Членство |
| `delete:members` | | Так | | Owner |
| `create:comments` | Так | Так | Так | Auth0 і видимість |
| `read:comments` | Так | Так | Так | Auth0 і видимість |
| `update:comments` | Власні | Власні та у своїй подорожі | Власні | Auth0, видимість, авторство або Owner |
| `delete:comments` | Власні | Власні та у своїй подорожі | Власні | Auth0, видимість, авторство або Owner |

Для операцій над подорожжю, точками та членством базовий дозвіл динамічних операцій — `read:trips`. Для зміни маршруту — `read:routes`. Сервер окремо викликає ресурсний обробник, який зіставляє `sub` із записом `TripMembers`. Глобальні `read:members`, `update:routes` або `update:trips` не розширюють роль у подорожі.

## API

| Ресурс | Запити |
| --- | --- |
| Маршрути | `GET, POST /api/routes`, `GET, PUT, DELETE /api/routes/{id}`, `POST /api/routes/{id}/share`, `POST /api/routes/{id}/copy` |
| Подорожі | `GET, POST /api/trips`, `GET, PUT, DELETE /api/trips/{tripId}` |
| Точки подорожі | `GET, POST /api/trips/{tripId}/itinerary`, `GET, PUT, DELETE /api/trips/{tripId}/itinerary/{itemId}`. Шлях `/items` також підтримується. |
| Учасники | `GET, POST /api/trips/{tripId}/members`, `PUT, DELETE /api/trips/{tripId}/members/{userId}` |
| Документи | `GET, POST /api/trips/{tripId}/documents`, `PUT, DELETE /api/trips/{tripId}/documents/{id}`, `GET /api/trips/{tripId}/documents/{id}/file` |
| Бронювання | Створюються або оновлюються разом із пунктом маршруту. Запити для завантаження файлу та видалення — `GET /api/trips/{tripId}/bookings/{id}/file`, `DELETE /api/trips/{tripId}/bookings/{id}`. |
| Колекції коментарів | `GET, POST /api/trips/{tripId}/comments`, `/api/routes/{id}/comments`, `/api/trips/{tripId}/itinerary/{itemId}/comments`, `/api/routes/{id}/points/{pointId}/comments` |
| Зміна і видалення коментарів | `PUT, DELETE /api/comments/{commentId}`. Для наявних клієнтів також доступний вкладений шлях коментаря до подорожі. |

Створення подорожі копіює метадані шаблону до окремого `Route`, а точки до `ItineraryItems`. `Route.TripId` унікальний для копій. Публічна подорож (`isPublic: true`) відкриває читання маршруту, точок і коментарів користувачам із потрібними дозволами. Список учасників і підтвердження бронювання доступні лише учасникам і власнику. Видалення копії маршруту прибирає її метадані й коментарі маршруту. Точки, бронювання та коментарі точок залишаються доступними через подорож.

Передавайте `Content-Type: application/json` для `POST` та `PUT`. Приклади тіл запитів наведено нижче.

```json
{"name":"Маршрут Києвом","points":[{"sequence":0,"itineraryItemTypeId":4,"title":"Музей","startDateTime":"2027-06-02T10:00:00","endDateTime":"2027-06-02T11:00:00"}]}
```

```json
{"routeId":5,"tripName":"Вихідні в Києві","destination":"Київ","tripCategoryId":1,"startDate":"2027-06-01","endDate":"2027-06-03","isPublic":true}
```

- `POST /api/trips/{id}/members` з `{"userId":2}` додає Participant за замовчуванням. Додайте `"role":"Observer"` для перегляду маршруту. `PUT /api/trips/{id}/members/{userId}` змінює цю роль. Також підтримується пошук запрошуваного локального користувача за `email`. Автора запиту сервер визначає за `sub`.
- `POST /api/routes/{id}/share` з `{}` повертає `{"routeId":12,"isShared":true,"url":"/api/routes/12"}`. Власник шаблону може встановити його видимість через `{"isShared":true}`. Видимість копії визначає `isPublic` подорожі.
- Коментар приймає `{"content":"Зустрічаємося біля входу"}`. Для редагування й видалення передайте `commentId` з відповіді, наприклад `trip-7`, `route-7` або `item-7`.
- Колекції подорожей, точок і учасників підтримують `page`, `pageSize`, `sortBy`, `sortOrder` і фільтри, доступні в Scalar. `404` приховує приватні ресурси від сторонніх облікових записів, а `403` означає, що операція заборонена.

Щоб змінити доступний маршрут як власний, в Angular виберіть **Редагувати у своїй копії**. Вебклієнт викликає `POST /api/routes/{id}/copy`. В Avalonia виберіть **Додати до моїх маршрутів**. Настільний клієнт зберігає приватний маршрут із точками під окремою назвою. У власному шаблоні можна додавати, редагувати й видаляти точки. Спільний хронологічний маршрут подорожі зберігається в `ItineraryItems`.

## Postman і Scalar

У [Scalar](https://localhost:7198/scalar/v1) кожна операція показує пов’язані сценарії Postman із роллю, очікуваним статусом і назвами перевірок. Scalar дає змогу відтворити запити вручну. Для автоматичного прогону використовуйте Postman або Newman. Після оновлення колекції імпортуйте її актуальну версію. Якщо середовище вже налаштовано, виберіть його в Postman. Оновіть токени, якщо закінчився строк їхньої дії.

За першого запуску імпортуйте [колекцію Postman](Web_API/Postman/TripPlanner.postman_collection.json) та [середовище](Web_API/Postman/TripPlanner.postman_environment.json). Колекція бере ID з попередніх відповідей, перевіряє статуси і наприкінці видаляє створені дані.

1. У Postman налаштуйте OAuth 2.0 **Authorization Code (With PKCE)** для зареєстрованого клієнта. Додайте callback URL, який показує Postman, до **Allowed Callback URLs** у Auth0. Використовуйте `https://<domain>/authorize`, `https://<domain>/oauth/token`, client ID застосунку та `audience` зі значенням ідентифікатора Trip Planner API. [Auth0 Authorization Code Flow with PKCE](https://auth0.com/docs/get-started/authentication-and-authorization-flow/authorization-code-flow-with-pkce)
2. Увійдіть у кожен акаунт окремо через Auth0 Universal Login. Для перемикання акаунтів використовуйте окремі браузерні сесії або `prompt=login`. Вставте access tokens у локальні значення `ownerToken`, `participantToken` та `readerToken`. Ідентифікатори користувачів колекція отримує через `/api/test/protected`.
3. Для основного прогону виберіть папки 01–04 у цьому порядку. Вони містять 134 запити та 198 перевірок. Колекція створює маршрут разом із подорожжю за вибраним шаблоном або з нуля. Вона перевіряє документи й бронювання з вкладеннями, ролі в різних подорожах і видаляє тестові записи.
4. Папка 05 містить два запити до імпорту демо-подорожей. Запускайте її з тестовим акаунтом власника, якщо хочете перевірити імпорт. Імпортовані демо-подорожі залишаться в акаунті.

Локальний інтеграційний прогін використовує тимчасову БД, окремий тестовий JWT-ключ і Newman. Він не потребує Auth0-акаунтів. Потрібні Node.js, npm і права створення БД на тестовому SQL Server.

```powershell
$env:TRIP_PLANNER_TEST_SQL = 'Server=(localdb)\MSSQLLocalDB;Integrated Security=True;Encrypt=False;TrustServerCertificate=True'
dotnet run --project .\Web_API\Verification\Web_API.Verification.csproj -- .\Web_API\Postman\TripPlanner.postman_collection.json
```

## Демонстрації ADO.NET

Запустіть із каталогу `Ado_NET`, щоб застосунок прочитав його `appsettings.json`.

```powershell
cd .\Ado_NET
dotnet run
```

Консольний проєкт додає демонстраційні дані, якщо вони ще відсутні. Сценарії CRUD, транзакцій, LINQ і конкурентного оновлення можна вмикати окремо в [Ado_NET/Program.cs](Ado_NET/Program.cs). Результат зворотного проєктування збережено в [Ado_NET/Scaffolded](Ado_NET/Scaffolded).

## Навантажувальний сценарій

Для [сценарію k6](Web_API/LoadTests/trip-planner-load.js) потрібні токен власника тестової подорожі з дозволами на створення та email іншого зареєстрованого користувача. Задайте ID тестової подорожі або підготуйте її за допомогою [SQL-прикладу](Web_API/Sql/seed_collection_test_data.sql).

```powershell
$env:BASE_URL = 'https://localhost:7198'
$env:AUTH_TOKEN = '<access token власника>'
$env:FIXTURE_TRIP_ID = '<ID тестової подорожі>'
$env:TEST_MEMBER_EMAIL = '<email учасника>'
k6 run .\Web_API\LoadTests\trip-planner-load.js
```

Звіт за замовчуванням записується в `k6-summary.json`. Щоб змінити шлях, установіть `RESULT_FILE`.

## Синхронізація з GitLab

Віддалений репозиторій `origin` вказує на GitHub. Для ручної публікації тієї самої історії на GitLab один раз додайте окремий віддалений репозиторій.

```powershell
git remote add gitlab https://gitlab.com/nastia_alek/kpz-trip-planner.git
```

Перед публікацією підтягніть відомості про обидва віддалені репозиторії. Якщо поточна гілка — `main`, синхронізуйте її з GitHub через `git merge --ff-only origin/main`. Перевірте список локальних гілок і пробний результат відправлення.

```powershell
git fetch origin
git fetch gitlab
git branch -vv
git push --dry-run gitlab --all
git push --dry-run gitlab --tags
```

Якщо пробне відправлення успішне й у списку саме ті гілки, які треба опублікувати, виконайте `git push gitlab --all` і `git push gitlab --tags`. Параметр `--all` відправляє всі **локальні** гілки. Гілки, які існують лише як `origin/…`, публікуйте окремо за потреби. Якщо GitLab відхилив відправлення через розбіжність історії, спочатку перевірте відмінності між гілками.
