using System.ComponentModel.DataAnnotations;
using Web_API.Validation;

namespace Web_API.Contracts;

public sealed class RoutePointWriteDto
{
    [Range(1, int.MaxValue)] public int ItineraryItemTypeId { get; init; }
    [Range(0, int.MaxValue)] public int Sequence { get; init; }
    [Required, NotWhiteSpace, StringLength(200)] public string Title { get; init; } = string.Empty;
    [StringLength(2000)] public string? Description { get; init; }
    public DateTime StartDateTime { get; init; }
    public DateTime EndDateTime { get; init; }
    [StringLength(400)] public string? Address { get; init; }
    [Range(typeof(decimal), "-90", "90")] public decimal? Latitude { get; init; }
    [Range(typeof(decimal), "-180", "180")] public decimal? Longitude { get; init; }
}

public sealed class RouteWriteDto
{
    [Required, NotWhiteSpace, StringLength(150)] public string Name { get; init; } = string.Empty;
    [StringLength(2000)] public string? Description { get; init; }
    public IReadOnlyList<RoutePointWriteDto>? Points { get; init; }
}

public sealed record RoutePointReadDto(int RoutePointId, int Sequence, int ItineraryItemTypeId,
    string Title, string? Description, DateTime StartDateTime, DateTime EndDateTime, string? Address,
    decimal? Latitude, decimal? Longitude);

public sealed record RouteReadDto(int RouteId, int OwnerId, string Name, string? Description,
    bool IsShared, DateTime CreatedAt, IReadOnlyList<RoutePointReadDto> Points, int? TripId = null);

public sealed class ShareRouteDto { public bool? IsShared { get; init; } }

public sealed record ShareRouteResult(int RouteId, bool IsShared);
public sealed record ShareRouteResponse(int RouteId, bool IsShared, string Url);
