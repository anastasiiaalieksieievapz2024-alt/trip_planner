using System;
using System.Collections.Generic;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal sealed class DemoTravelData
{
    public DemoTravelData()
    {
        var lviv = new TravelRoute("Історичний Львів", "Пішохідний маршрут центром міста",
        [
            new("Площа Ринок", "площа Ринок, Львів", 49.8417m, 24.0316m),
            new("Оперний театр", "проспект Свободи, 28, Львів", 49.8442m, 24.0261m),
        ]);
        var yaremche = new TravelRoute("Карпатські вихідні", "Прогулянка Яремчем",
        [
            new("Водоспад Пробій", "Яремче", 48.43921m, 24.53903m),
            new("Сувенірний ринок", "вулиця Свободи, Яремче", 48.44053m, 24.54025m),
        ]);
        Routes = [lviv, yaremche];
        Trips =
        [
            new("Вихідні у Львові", "Львів", lviv,
            [
                new("Прибуття потягом", new DateTime(2027, 1, 16, 9, 0, 0), "Головний вокзал", 49.8391m, 24.0027m),
                new("Екскурсія містом", new DateTime(2027, 1, 16, 13, 30, 0), "Площа Ринок", 49.8417m, 24.0316m),
            ]) { CoverPath = "/images/travel-01.jpg" },
            new("Поїздка в Карпати", "Яремче", yaremche,
            [
                new("Заселення", new DateTime(2027, 2, 6, 12, 0, 0), "Яремче", 48.4492m, 24.5519m),
                new("Прогулянка до водоспаду", new DateTime(2027, 2, 6, 15, 0, 0), "Водоспад Пробій", 48.43921m, 24.53903m),
            ]) { CoverPath = "/images/carpathian-valley.jpg" },
        ];
    }

    public IReadOnlyList<TravelRoute> Routes { get; }

    public IReadOnlyList<Trip> Trips { get; }
}
