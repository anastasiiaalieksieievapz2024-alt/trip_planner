using System.ComponentModel.DataAnnotations;
using Web_API.Validation;

namespace Web_API.Contracts;

/// <summary>Спільні поля запиту для створення та повного оновлення поїздки.</summary>
public abstract class TripWriteDto : IValidatableObject
{
    [Required, NotWhiteSpace, StringLength(150)] public string TripName { get; init; } = string.Empty;
    [Required, NotWhiteSpace, StringLength(200)] public string Destination { get; init; } = string.Empty;
    [Range(1, int.MaxValue)] public int TripCategoryId { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public bool? IsPublic { get; init; }
    [StringLength(2000)] public string? Description { get; init; }
    [StringLength(1000)] public string? PlanningNotes { get; init; }

    [StringLength(1600)] public string? CoverUrl { get; init; }
    [RegularExpression("^(solo|group)$")] public string? TravelType { get; init; }
    [RegularExpression("^(planned|active|completed|draft|cancelled)$")] public string? Status { get; init; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(CoverUrl) &&
            !(CoverUrl.StartsWith("/images/", StringComparison.Ordinal) && !CoverUrl.Contains("..") && !CoverUrl.Contains('\\')) &&
            !(Uri.TryCreate(CoverUrl, UriKind.Absolute, out var cover) && cover.Scheme == Uri.UriSchemeHttps))
            yield return new ValidationResult("Вкажіть HTTPS-посилання на обкладинку.", [nameof(CoverUrl)]);
        if (StartDate == default)
            yield return new ValidationResult("Вкажіть дату початку поїздки.", [nameof(StartDate)]);
        if (EndDate == default)
            yield return new ValidationResult("Вкажіть дату завершення поїздки.", [nameof(EndDate)]);
        if (StartDate != default && EndDate != default && EndDate < StartDate)
            yield return new ValidationResult("Дата завершення має бути не раніше дати початку.", [nameof(EndDate)]);
    }
}

/// <summary>Дані для створення поїздки.</summary>
public sealed class CreateTripDto : TripWriteDto
{
    [Range(0, int.MaxValue)] public int RouteId { get; init; }
    public bool StartEmpty { get; init; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var error in base.Validate(validationContext)) yield return error;
        if (RouteId == 0 && !StartEmpty)
            yield return new ValidationResult("Виберіть шаблон маршруту.", [nameof(RouteId)]);
    }
}

/// <summary>Дані для повного оновлення поїздки.</summary>
public sealed class UpdateTripDto : TripWriteDto { }

/// <summary>Дані поїздки, які повертає API.</summary>
public sealed record TripReadDto(int TripId, string TripName, string Destination, DateOnly StartDate,
    DateOnly EndDate, string? Description, int TripCategoryId, string Category,
    int? RouteId = null, int? SourceRouteId = null, bool IsPublic = false,
    bool CanManage = false, string? PlanningNotes = null, string? CoverUrl = null,
    string? TravelType = null, string? Status = null, IReadOnlyList<string>? MemberNames = null, bool CanCollaborate = false);

public sealed record TripCategoryReadDto(int TripCategoryId, string Name);
