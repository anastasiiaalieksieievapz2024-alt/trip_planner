namespace Kpz.Lab2.Models;

// Сутності доменної моделі подорожей, які EF Core відображає на таблиці бази даних.
public sealed class TripCategory
{
    public int TripCategoryId { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public ICollection<Trip> Trips { get; } = new List<Trip>();
}

// Довідковий тип пункту маршруту, наприклад транспорт, проживання або активність.
public sealed class ItineraryItemType
{
    public int ItineraryItemTypeId { get; set; }
    public required string Name { get; set; }
    public ICollection<ItineraryItem> Items { get; } = new List<ItineraryItem>();
}

// Користувач системи та його зв’язки з поїздками.
public sealed class User
{
    // Первинний ключ користувача.
    public int UserId { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    // Ідентифікатор користувача з перевіреного твердження sub від Auth0.
    public string? Auth0Subject { get; set; }
    // У базі зберігається хеш пароля, а не сам пароль.
    public required string PasswordHash { get; set; }
    public DateTime CreatedAt { get; set; }
    // Поїздки, якими користувач володіє, та поїздки, учасником яких він є.
    public ICollection<Trip> OwnedTrips { get; } = new List<Trip>();
    public ICollection<TripMember> TripMemberships { get; } = new List<TripMember>();
    public ICollection<TripComment> TripComments { get; } = new List<TripComment>();
    public ICollection<Route> Routes { get; } = new List<Route>();
}

// Шаблон маршруту або його копія для подорожі. Точки подорожі зберігаються в ItineraryItems.
public sealed class Route
{
    public int RouteId { get; set; }
    public int OwnerId { get; set; }
    public int? TripId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public bool IsShared { get; set; }
    public DateTime CreatedAt { get; set; }
    public User Owner { get; set; } = null!;
    public Trip? Trip { get; set; }
    public ICollection<RoutePoint> Points { get; } = new List<RoutePoint>();
}

public sealed class RoutePoint
{
    public int RoutePointId { get; set; }
    public int RouteId { get; set; }
    public int ItineraryItemTypeId { get; set; }
    public int Sequence { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    public string? Address { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public Route Route { get; set; } = null!;
    public ItineraryItemType Type { get; set; } = null!;
}

// Поїздка з власником, категорією, учасниками, маршрутом і документами.
public sealed class Trip
{
    public int TripId { get; set; }
    public int? SourceRouteId { get; set; }
    public bool IsPublic { get; set; }
    // Зовнішній ключ на користувача-власника.
    public int OwnerId { get; set; }
    // Зовнішній ключ на довідник категорій поїздок.
    public int TripCategoryId { get; set; }
    public required string TripName { get; set; }
    public required string Destination { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    // Необов’язковий опис поїздки.
    public string? Description { get; set; }
    // Додаткові нотатки планування, додані окремою міграцією.
    public string? PlanningNotes { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(1600)]
    public string? CoverUrl { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(12)]
    public string? TravelType { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(12)]
    public string? Status { get; set; }
    public int? DemoNumber { get; set; }
    // Токен rowversion для виявлення конкурентних змін у SQL Server.
    public byte[] RowVersion { get; set; } = [];
    // Навігаційне посилання на власника поїздки.
    public User Owner { get; set; } = null!;
    public TripCategory Category { get; set; } = null!;
    public Route? SourceRoute { get; set; }
    public Route? Route { get; set; }
    public ICollection<TripMember> Members { get; } = new List<TripMember>();
    public ICollection<ItineraryItem> ItineraryItems { get; } = new List<ItineraryItem>();
    public ICollection<TripDocument> Documents { get; } = new List<TripDocument>();
    public ICollection<TripComment> Comments { get; } = new List<TripComment>();
}

// Зв’язувальна сутність «учасник поїздки» з композитним ключем TripId і UserId.
public sealed class TripMember
{
    public int TripId { get; set; }
    public int UserId { get; set; }
    public required string Role { get; set; }
    public DateTime JoinedAt { get; set; }
    public Trip Trip { get; set; } = null!;
    public User User { get; set; } = null!;
}

// Коментар користувача до спільної поїздки.
public sealed class TripComment
{
    public int TripCommentId { get; set; }
    public int TripId { get; set; }
    public int UserId { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Trip Trip { get; set; } = null!;
    public User User { get; set; } = null!;
}

public sealed class RouteComment
{
    public int RouteCommentId { get; set; }
    public int RouteId { get; set; }
    public int UserId { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Route Route { get; set; } = null!;
    public User User { get; set; } = null!;
}

public sealed class ItineraryItemComment
{
    public int ItineraryItemCommentId { get; set; }
    public int? ItineraryItemId { get; set; }
    public int? RoutePointId { get; set; }
    public int UserId { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public ItineraryItem? ItineraryItem { get; set; }
    public RoutePoint? RoutePoint { get; set; }
    public User User { get; set; } = null!;
}

// Запланована подія або зупинка в маршруті поїздки.
public sealed class ItineraryItem
{
    public int ItemId { get; set; }
    public int TripId { get; set; }
    // Зовнішній ключ на довідник типів пунктів маршруту.
    public int ItineraryItemTypeId { get; set; }
    public int? RouteSequence { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(16)]
    public string? TransportMode { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(1000)]
    public string? Notes { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    public string? Address { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    // Навігаційне посилання на поїздку, до якої належить пункт.
    public Trip Trip { get; set; } = null!;
    public ItineraryItemType Type { get; set; } = null!;
    public ICollection<Booking> Bookings { get; } = new List<Booking>();
}

// Бронювання, пов’язане з конкретним пунктом маршруту.
public sealed class Booking
{
    public int BookingId { get; set; }
    public int ItemId { get; set; }
    public required string BookingNumber { get; set; }
    public required string Provider { get; set; }
    public DateTime BookingDate { get; set; }
    public decimal Price { get; set; }
    public required string Status { get; set; }
    public string? ConfirmationDetails { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(3)]
    public string? Currency { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(255)]
    public string? FileName { get; set; }
    public byte[]? FileContent { get; set; }
    public ItineraryItem Item { get; set; } = null!;
}

// Метадані документа, прикріпленого до поїздки.
public sealed class TripDocument
{
    public int DocumentId { get; set; }
    public int TripId { get; set; }
    public required string DocumentName { get; set; }
    public required string DocumentType { get; set; }
    public required string FilePath { get; set; }
    public bool IsRequired { get; set; }
    public bool IsReady { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(255)]
    public string? FileName { get; set; }
    public byte[]? FileContent { get; set; }
    public DateOnly? ExpirationDate { get; set; }
    public Trip Trip { get; set; } = null!;
}
