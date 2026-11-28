using System.ComponentModel.DataAnnotations;
using Web_API.Validation;

namespace Web_API.Contracts;

public sealed class TripCommentWriteDto
{
    [Required, NotWhiteSpace, StringLength(2000)]
    public string Content { get; init; } = string.Empty;
}

public sealed record TripCommentReadDto(
    int TripCommentId, int TripId, int UserId, string Author, string Content,
    DateTime CreatedAt, DateTime? UpdatedAt)
{
    public string CommentId => $"trip-{TripCommentId}";
}

public sealed record RouteCommentReadDto(
    int RouteCommentId, int? TripId, int RouteId, int UserId, string Author, string Content,
    DateTime CreatedAt, DateTime? UpdatedAt)
{
    public string CommentId => $"route-{RouteCommentId}";
}

public sealed record ItineraryItemCommentReadDto(
    int ItineraryItemCommentId, int? TripId, int? RouteId, int? ItineraryItemId, int UserId,
    string Author, string Content, DateTime CreatedAt, DateTime? UpdatedAt, int? RoutePointId = null)
{
    public string CommentId => $"item-{ItineraryItemCommentId}";
}
