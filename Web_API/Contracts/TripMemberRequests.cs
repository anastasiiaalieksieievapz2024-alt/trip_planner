using System.ComponentModel.DataAnnotations;
using Web_API.Validation;

namespace Web_API.Contracts;

/// <summary>Запит на додавання зареєстрованого користувача до поїздки.</summary>
public sealed class AddTripMemberDto
{
    [EmailAddress, StringLength(254)]
    public string? Email { get; init; }

    [Range(1, int.MaxValue)]
    public int? UserId { get; init; }

    [Required, RegularExpression("^(Participant|TripParticipant)$", ErrorMessage = "Only Participant is accepted.")]
    public string Role { get; init; } = TripMemberRoles.Participant;
}

public static class TripMemberRoles
{
    public const string Owner = "Owner";
    // Reader is a global capability; trip membership is always collaborative participation.
    public const string Participant = "Participant";
}

/// <summary>Дані учасника поїздки, які повертає API.</summary>
public sealed record TripMemberReadDto(int UserId, string FullName, string Email, string Role, DateTime JoinedAt);
