using System.Text;
using Kpz.Lab2.Models;
using Web_API.Contracts;
using Route = Kpz.Lab2.Models.Route;

namespace Web_API.Services;

internal static class DemoTripCatalog
{
    internal sealed record Place(string Name, string Address, decimal Latitude, decimal Longitude, int Day, int Type = 4, string? Mode = null);
    internal sealed record Demo(int Number, string Name, string Destination, string Description, DateOnly Start,
        int Days, int People, string Status, string Mode, string Currency, string Hotel, string Documents, params Place[] Places);

    public static IReadOnlyList<Demo> Trips { get; } =
    [
        new(1, "Історичний Львів", "Львів, Україна", "Два дні серед львівських кам’яниць, музейних залів і панорам старого міста.",
            new(2027, 6, 12), 2, 1, "planned", "walk", "UAH", "Готель «Леополіс»", "Квиток на потяг",
            new("Львівський залізничний вокзал", "пл. Двірцева, 1", 49.8398m, 23.9946m, 0, 1, "rail"),
            new("Собор Святого Юра", "пл. Святого Юра, 5", 49.8384m, 24.0128m, 0),
            new("Оперний театр", "просп. Свободи, 28", 49.8441m, 24.0263m, 0),
            new("Площа Ринок", "пл. Ринок, Львів", 49.8415m, 24.0316m, 0),
            new("Палац Потоцьких", "вул. Коперника, 15", 49.8374m, 24.0269m, 1),
            new("Високий Замок", "вул. Замкова, Львів", 49.8484m, 24.0398m, 1)),
        new(2, "Подорож нафтовим краєм", "Дрогобиччина, Україна", "Автомандрівка до солеварні, нафтових міст, курортів і фортеці Тустань.",
            new(2027, 6, 18), 3, 4, "planned", "car", "UAH", "Курортний готель у Трускавці", "Посвідчення водія|Документи на автомобіль",
            new("Львів", "пл. Ринок, Львів", 49.8397m, 24.0297m, 0, 1),
            new("Дрогобич", "пл. Ринок, Дрогобич", 49.3502m, 23.5056m, 0),
            new("Борислав", "центральна частина Борислава", 49.2867m, 23.4214m, 0),
            new("Трускавець", "центральний курортний парк", 49.2784m, 23.5051m, 1),
            new("Східниця", "вул. Золота Баня, Східниця", 49.2283m, 23.3486m, 1),
            new("Фортеця Тустань", "Урич, Сколівські Бескиди", 49.1917m, 23.4108m, 2),
            new("Львів — повернення", "пл. Ринок, Львів", 49.8397m, 24.0297m, 2, 1)),
        new(3, "Вікенд у Парижі", "Париж, Франція", "Картини Лувру, набережні Сени й вечірня прогулянка Монмартром.",
            new(2027, 6, 25), 3, 1, "active", "walk", "EUR", "Готель біля Шатле", "Закордонний паспорт|Посадковий талон|Страховий поліс",
            new("Аеропорт Шарль-де-Голль", "95700 Roissy-en-France", 49.0097m, 2.5479m, 0, 1, "flight"),
            new("Лувр", "Rue de Rivoli, 75001 Paris", 48.8606m, 2.3376m, 0, 4, "rail"),
            new("Собор Нотр-Дам", "6 Parvis Notre-Dame", 48.8530m, 2.3499m, 1),
            new("Ейфелева вежа", "5 Avenue Anatole France", 48.8584m, 2.2945m, 1, 4, "metro"),
            new("Тріумфальна арка", "Place Charles de Gaulle", 48.8738m, 2.2950m, 2),
            new("Базиліка Сакре-Кер", "35 Rue du Chevalier de la Barre", 48.8867m, 2.3431m, 2, 4, "metro")),
        new(4, "Європейський залізничний тур", "Польща, Німеччина, Чехія, Австрія, Угорщина", "Вісім міст, денні потяги й пересадки з часом на прогулянки.",
            new(2027, 7, 1), 10, 3, "planned", "rail", "EUR", "Вокзальний готель у Кракові", "Закордонний паспорт|Залізничні квитки|Страховий поліс",
            new("Львів", "пл. Двірцева, Львів", 49.8397m, 24.0297m, 0, 1),
            new("Перемишль", "центр, Przemyśl", 49.7835m, 22.7744m, 1, 1),
            new("Краків", "центр, Kraków", 50.0647m, 19.9450m, 2, 1),
            new("Вроцлав", "центр, Wrocław", 51.1079m, 17.0385m, 3, 1),
            new("Берлін", "центр, Berlin", 52.5200m, 13.4050m, 4, 1),
            new("Прага", "центр, Praha", 50.0755m, 14.4378m, 5, 1),
            new("Відень", "центр, Wien", 48.2082m, 16.3738m, 7, 1),
            new("Будапешт", "центр, Budapest", 47.4979m, 19.0402m, 9, 1)),
        new(5, "Карпатська пригода", "Українські Карпати", "Водоспади, віадуки та сходження на Говерлу з ночівлями в горах.",
            new(2027, 7, 15), 6, 5, "draft", "car", "UAH", "Садиба у Ворохті", "Посвідчення водія|Поліс для активного відпочинку|Офлайн-карта стежок",
            new("Львів", "центр Львова", 49.8397m, 24.0297m, 0, 1),
            new("Івано-Франківськ", "центральна частина міста", 48.9226m, 24.7111m, 0),
            new("Яремче", "вул. Свободи, Яремче", 48.4498m, 24.5534m, 1),
            new("Водоспад Пробій", "вул. Петраша, Яремче", 48.4395m, 24.5390m, 1, 4, "walk"),
            new("Ворохта", "центр Ворохти", 48.2847m, 24.5653m, 2),
            new("Говерла", "Чорногірський хребет", 48.1603m, 24.5000m, 3, 4, "walk"),
            new("Буковель", "Поляниця, туристичний комплекс", 48.3530m, 24.4120m, 5)),
        new(6, "Античний Рим", "Рим, Італія", "Рим удвох. Від Колізею й Форуму до вечірніх площ і прогулянки вздовж Тибру.",
            new(2027, 8, 1), 5, 2, "planned", "walk", "EUR", "Готель у районі Монті", "Закордонний паспорт|Посадковий талон|Квитки до Колізею|Страховий поліс",
            new("Аеропорт Ф’юмічіно", "Via dell’Aeroporto di Fiumicino", 41.8003m, 12.2389m, 0, 1, "flight"),
            new("Колізей", "Piazza del Colosseo, 1", 41.8902m, 12.4922m, 0, 4, "car"),
            new("Римський форум", "Via della Salara Vecchia, 5/6", 41.8925m, 12.4853m, 1),
            new("Пантеон", "Piazza della Rotonda", 41.8986m, 12.4769m, 2),
            new("Фонтан Треві", "Piazza di Trevi", 41.9009m, 12.4833m, 2),
            new("Площа Святого Петра", "Piazza San Pietro, Ватикан", 41.9022m, 12.4573m, 3),
            new("Замок Святого Ангела", "Lungotevere Castello, 50", 41.9031m, 12.4663m, 4)),
        new(7, "Японія: від Токіо до Осаки", "Японія", "Міські горизонти, Фудзі, храмові ворота Кіото та фінал в Осаці.",
            new(2027, 8, 10), 13, 4, "planned", "rail", "JPY", "Готель у Сібуї", "Закордонний паспорт|Посадкові талони|Квитки Shinkansen|Страховий поліс",
            new("Аеропорт Наріта", "1 Furugome, Narita", 35.7720m, 140.3929m, 0, 1, "flight"),
            new("Токіо, перехрестя Сібуя", "Shibuya Station, Tokyo", 35.6595m, 139.7005m, 1),
            new("Токійська телевежа", "4 Chome-2-8 Shibakoen", 35.6586m, 139.7454m, 2, 4, "metro"),
            new("Гора Фудзі", "Fuji-Hakone-Izu, район Фудзі", 35.3606m, 138.7274m, 4, 4, "bus"),
            new("Кіото, храм Фусімі Інарі", "68 Fukakusa Yabunouchicho", 34.9671m, 135.7727m, 6),
            new("Нара, парк Нара", "Nara Park, Nara", 34.6851m, 135.8430m, 8),
            new("Осака, Осакський замок", "1-1 Osakajo, Chuo Ward", 34.6873m, 135.5262m, 10),
            new("Аеропорт Кансай", "1 Senshukukokita, Izumisano", 34.4347m, 135.2440m, 12, 1, "rail")),
        new(8, "Подорож узбережжям Італії", "Кампанія, Італія", "Дорога від Неаполя до Салерно з археологією Помпей і поромом на Капрі.",
            new(2027, 9, 1), 8, 4, "completed", "car", "EUR", "Готель у Сорренто", "Закордонний паспорт|Посвідчення водія|Договір оренди|Квитки на пором",
            new("Неаполь", "центр Napoli", 40.8518m, 14.2681m, 0, 1),
            new("Помпеї", "Pompei, Metropolitan City of Naples", 40.7508m, 14.4869m, 1),
            new("Сорренто", "центр Sorrento", 40.6263m, 14.3758m, 2),
            new("Острів Капрі", "Marina Grande, Capri", 40.5532m, 14.2222m, 3, 1, "sea"),
            new("Позітано", "Spiaggia Grande, Positano", 40.6281m, 14.4849m, 4, 4, "sea"),
            new("Амальфі", "центр Amalfi", 40.6340m, 14.6027m, 5),
            new("Салерно", "центр Salerno", 40.6824m, 14.7681m, 7)),
        new(9, "Космічна подорож Флоридою", "Флорида, США", "Від ракетних ангарів Атлантики до мангрів Еверглейдс і заходу сонця в Кі-Весті.",
            new(2027, 9, 15), 7, 1, "cancelled", "car", "USD", "Мотель у Коко-Біч", "Закордонний паспорт|Дозвіл на в’їзд|Посвідчення водія|Договір оренди авто",
            new("Міжнародний аеропорт Орландо", "1 Jeff Fuqua Blvd, Orlando", 28.4312m, -81.3081m, 0, 1, "flight"),
            new("Орландо", "Downtown Orlando", 28.5383m, -81.3792m, 0, 3),
            new("Космічний центр Кеннеді", "Space Commerce Way, Merritt Island", 28.5233m, -80.6819m, 1),
            new("Коко-Біч", "Cocoa Beach, Brevard County", 28.3200m, -80.6076m, 2),
            new("Маямі", "Downtown Miami", 25.7617m, -80.1918m, 3),
            new("Еверглейдс, центр Ernest F. Coe", "40001 State Road 9336, Homestead", 25.3953m, -80.5830m, 4),
            new("Кі-Вест", "Old Town Key West", 24.5551m, -81.7800m, 6)),
        new(10, "Скандинавський круїз", "Данія, Швеція та Норвегія", "Портові міста, фіорди й повернення до Копенгагена морем.",
            new(2027, 10, 1), 12, 6, "planned", "sea", "EUR", "Каюти на круїзному судні", "Закордонний паспорт|Круїзний ваучер|Багажні ярлики|Страховий поліс",
            new("Копенгаген", "центр København", 55.6761m, 12.5683m, 0, 1, "rail"),
            new("Мальме", "центр Malmö", 55.6050m, 13.0038m, 1, 1, "rail"),
            new("Гетеборг", "центр Göteborg", 57.7089m, 11.9746m, 3),
            new("Осло", "центр Oslo", 59.9139m, 10.7522m, 5),
            new("Берген", "Bryggen, Bergen", 60.3913m, 5.3221m, 7),
            new("Ставангер", "центр Stavanger", 58.9700m, 5.7331m, 9),
            new("Копенгаген — повернення", "центр København", 55.6761m, 12.5683m, 11, 1)),
    ];

    public static Trip Create(Demo demo, int ownerId)
    {
        var trip = new Trip
        {
            OwnerId = ownerId, DemoNumber = demo.Number, TripName = demo.Name, Destination = demo.Destination,
            TripCategoryId = 1, Description = demo.Description, StartDate = demo.Start,
            EndDate = demo.Start.AddDays(demo.Days - 1), Status = demo.Status,
            TravelType = demo.People == 1 ? "solo" : "group", CoverUrl = demo.Number == 6 ? "/images/rome-panorama.jpg" : $"/images/travel-{demo.Number:00}.jpg",
            PlanningNotes = "Час подій указано за місцевим часом. Перевірте квитки й умови скасування перед виїздом.",
            Route = new Route { OwnerId = ownerId, Name = demo.Name, Description = demo.Description }
        };
        trip.Members.Add(new TripMember { UserId = ownerId, Role = TripMemberRoles.Owner });
        var dailyCount = new Dictionary<int, int>();
        foreach (var place in demo.Places)
        {
            var slot = dailyCount.GetValueOrDefault(place.Day);
            dailyCount[place.Day] = slot + 1;
            Add(place, place.Day, 9 + slot * 2, place.Type,
                $"Запланована зупинка: {place.Name}. {demo.Description}", slot == 0 && place.Type is 1 or 4);
        }

        var arrival = demo.Places[0];
        var baseStop = demo.Places.FirstOrDefault(x => x.Type == 4) ?? demo.Places[1];
        Add(arrival with { Name = "Трансфер від місця прибуття до житла" }, 0, 10, 3,
            $"Посадка біля точки «{arrival.Name}». Підтвердження водія збережено в бронюванні.", true);
        Add(baseStop with { Name = demo.Hotel, Mode = "" }, baseStop.Day, 18, 2,
            "Заселення після 18:00. Підготуйте документ і підтвердження бронювання.", true);
        Add(baseStop with { Name = "Вечеря в місцевому ресторані", Mode = "" }, baseStop.Day, 20, 5,
            "Заброньований столик. Уточніть алергени під час замовлення.", true);
        if (demo.Places.All(x => x.Type != 4))
            Add(baseStop with { Name = "Пішохідна екскурсія центром", Mode = "walk" }, baseStop.Day, 16, 4,
                "Зустріч із гідом на центральній площі.", true);

        foreach (var name in new[] { "Посвідчення особи", "Підтвердження проживання" }.Concat(demo.Documents.Split('|')))
        {
            var ready = trip.Documents.Count % 3 != 1;
            trip.Documents.Add(new TripDocument
            {
                DocumentName = name, DocumentType = name.Contains("паспорт") || name.Contains("особи") ? "Особисті" : "Подорож",
                IsRequired = true, IsReady = ready, FilePath = "",
                ExpirationDate = demo.Start.AddMonths(6),
                FileName = name == "Підтвердження проживання" ? "demo-reservation.txt" : null,
                FileContent = name == "Підтвердження проживання"
                    ? Encoding.UTF8.GetBytes($"Демонстраційний документ. {demo.Name}. {demo.Hotel}.") : null
            });
        }
        return trip;

        void Add(Place place, int day, int hour, int type, string description, bool booked)
        {
            var start = demo.Start.AddDays(day).ToDateTime(new TimeOnly(hour, 0));
            var item = new ItineraryItem
            {
                ItineraryItemTypeId = type, Title = place.Name, Address = place.Address,
                StartDateTime = start, EndDateTime = start.AddMinutes(type == 3 ? 45 : 90),
                Latitude = place.Latitude, Longitude = place.Longitude, Description = description,
                Notes = type == 4 ? "Прибути за 15 хвилин. Мати офлайн-карту й воду." : "Час вказано за місцевим часовим поясом.",
                TransportMode = place.Mode ?? (type == 3 ? "car" : demo.Mode)
            };
            if (booked)
            {
                var number = $"TP-{demo.Number:00}-{trip.ItineraryItems.Count + 1:00}";
                var basePrice = type switch { 2 => 120, 1 => 85, 3 => 30, 5 => 25, _ => 18 };
                item.Bookings.Add(new Booking
                {
                    BookingNumber = number, Provider = type == 2 ? demo.Hotel : place.Name,
                    Status = demo.Status == "cancelled" ? "cancelled" : type == 5 ? "pending" : "confirmed",
                    Currency = demo.Currency,
                    Price = basePrice * (demo.Currency switch { "UAH" => 42, "JPY" => 155, _ => 1 }),
                    BookingDate = start.AddDays(-21), ConfirmationDetails = "Демонстраційне підтвердження. Оплату не здійснено.",
                    FileName = $"{number}.txt", FileContent = Encoding.UTF8.GetBytes($"Trip Planner | {number} | {place.Name}")
                });
            }
            trip.ItineraryItems.Add(item);
        }
    }
}
