-- Повторюване заповнення тестових даних для пагінації, фільтрації та сортування колекцій.
-- Виконуйте в локальній базі KpzDb.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @OwnerSubject nvarchar(200) = NULL;
DECLARE @ParticipantSubject nvarchar(200) = NULL;
DECLARE @OwnerId int = (SELECT UserId FROM dbo.Users WHERE Auth0Subject = @OwnerSubject);
DECLARE @ParticipantId int = (SELECT UserId FROM dbo.Users WHERE Auth0Subject = @ParticipantSubject);
DECLARE @Lviv nvarchar(200) = NCHAR(1051) + NCHAR(1100) + NCHAR(1074) + NCHAR(1110) + NCHAR(1074);
DECLARE @AirportTitle nvarchar(150) =
    NCHAR(1058) + NCHAR(1077) + NCHAR(1089) + NCHAR(1090) + NCHAR(1086) + NCHAR(1074) + NCHAR(1080) + NCHAR(1081) + N' ' +
    NCHAR(1072) + NCHAR(1077) + NCHAR(1088) + NCHAR(1086) + NCHAR(1087) + NCHAR(1086) + NCHAR(1088) + NCHAR(1090) + N' ' +
    NCHAR(1084) + NCHAR(1072) + NCHAR(1088) + NCHAR(1096) + NCHAR(1088) + NCHAR(1091) + NCHAR(1090);
DECLARE @FlightTypeId int;

IF @OwnerId IS NULL OR @ParticipantId IS NULL OR @OwnerId = @ParticipantId
    THROW 50010, 'Expected test users were not found in dbo.Users.', 1;

-- Створюємо окрему тестову подорож, щоб зберегти власника наявної подорожі.
IF NOT EXISTS (SELECT 1 FROM dbo.Trips WHERE TripName = N'Collection Primary Lviv' AND OwnerId = @OwnerId)
    INSERT dbo.Trips (OwnerId, TripCategoryId, TripName, Destination, StartDate, EndDate)
    VALUES (@OwnerId, 1, N'Collection Primary Lviv', @Lviv, '2026-10-01', '2026-10-07');

DECLARE @FixtureTripId int = (SELECT MIN(TripId) FROM dbo.Trips
    WHERE TripName = N'Collection Primary Lviv' AND OwnerId = @OwnerId);

-- Додаємо ще дві подорожі до Львова, щоб запит із pageSize=5 мав другу сторінку.
IF NOT EXISTS (SELECT 1 FROM dbo.Trips WHERE TripName = N'Collection Pagination Lviv A' AND OwnerId = @OwnerId)
    INSERT dbo.Trips (OwnerId, TripCategoryId, TripName, Destination, StartDate, EndDate, Description)
    VALUES (@OwnerId, 1, N'Collection Pagination Lviv A', @Lviv, '2026-12-20', '2026-12-24', N'Test data for collection pagination.');

IF NOT EXISTS (SELECT 1 FROM dbo.Trips WHERE TripName = N'Collection Pagination Lviv B' AND OwnerId = @OwnerId)
    INSERT dbo.Trips (OwnerId, TripCategoryId, TripName, Destination, StartDate, EndDate, Description)
    VALUES (@OwnerId, 1, N'Collection Pagination Lviv B', @Lviv, '2027-01-10', '2027-01-14', N'Test data for collection pagination.');

IF NOT EXISTS (SELECT 1 FROM dbo.ItineraryItemTypes WHERE Name = N'Flight')
    INSERT dbo.ItineraryItemTypes (Name) VALUES (N'Flight');

SELECT @FlightTypeId = ItineraryItemTypeId
FROM dbo.ItineraryItemTypes
WHERE Name = N'Flight';

-- Шість відповідних записів гарантують наявність наступної сторінки за розміру 5.
;WITH NumberedStops AS
(
    SELECT n FROM (VALUES (1), (2), (3), (4), (5), (6)) AS numbers(n)
)
INSERT dbo.ItineraryItems
    (TripId, ItineraryItemTypeId, Title, Description, StartDateTime, EndDateTime, Address, Latitude, Longitude)
SELECT
    @FixtureTripId,
    @FlightTypeId,
    CONCAT(@AirportTitle, N' ', n),
    N'Test stop for itinerary filtering and pagination.',
    DATEADD(hour, (n - 1) * 2, CAST('2026-10-04T09:00:00' AS datetime2)),
    DATEADD(hour, (n - 1) * 2 + 1, CAST('2026-10-04T09:00:00' AS datetime2)),
    N'Lviv airport',
    49.8397,
    24.0297
FROM NumberedStops
WHERE NOT EXISTS
(
    SELECT 1 FROM dbo.ItineraryItems i
    WHERE i.TripId = @FixtureTripId AND i.ItineraryItemTypeId = @FlightTypeId AND i.Title = CONCAT(@AirportTitle, N' ', n)
);

DECLARE @TestTrips TABLE (TripId int PRIMARY KEY);
INSERT @TestTrips (TripId)
SELECT TripId FROM dbo.Trips
WHERE OwnerId = @OwnerId AND TripName IN
    (N'Collection Primary Lviv', N'Collection Pagination Lviv A', N'Collection Pagination Lviv B');

INSERT dbo.TripMembers (TripId, UserId, Role)
SELECT t.TripId, u.UserId, u.Role
FROM @TestTrips t
CROSS JOIN (VALUES (@OwnerId, N'Owner'), (@ParticipantId, N'Participant')) u(UserId, Role)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.TripMembers m WHERE m.TripId = t.TripId AND m.UserId = u.UserId
);

INSERT dbo.Routes (TripId, OwnerId, Name, Description, IsShared)
SELECT t.TripId, t.OwnerId, t.TripName, t.Description, 0
FROM dbo.Trips t JOIN @TestTrips f ON f.TripId = t.TripId
WHERE NOT EXISTS (SELECT 1 FROM dbo.Routes r WHERE r.TripId = t.TripId);

COMMIT TRANSACTION;

-- Передайте цей ідентифікатор як FIXTURE_TRIP_ID у тесті навантаження k6.
SELECT @FixtureTripId AS FixtureTripId;

-- Показуємо записи для перевірки після виконання.
SELECT t.TripId, t.TripName, t.Destination, t.OwnerId, owner.Email AS OwnerEmail,
       participant.Email AS ParticipantEmail, tm.Role AS ParticipantRole
FROM @TestTrips testTrip
JOIN dbo.Trips t ON t.TripId = testTrip.TripId
JOIN dbo.Users owner ON owner.UserId = t.OwnerId
JOIN dbo.TripMembers tm ON tm.TripId = t.TripId AND tm.UserId = @ParticipantId
JOIN dbo.Users participant ON participant.UserId = tm.UserId
ORDER BY t.TripId;

SELECT COUNT(*) AS MatchingAirportFlights
FROM dbo.ItineraryItems i
JOIN dbo.ItineraryItemTypes type ON type.ItineraryItemTypeId = i.ItineraryItemTypeId
WHERE i.TripId = @FixtureTripId AND type.Name = N'Flight' AND i.Title LIKE N'%' + @AirportTitle + N'%';
