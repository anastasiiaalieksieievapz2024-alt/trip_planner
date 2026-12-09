using System.ComponentModel.DataAnnotations;

namespace Web_API.Contracts;

/// <summary>Підтвердження бронювання для пункту маршруту.</summary>
public sealed record BookingConfirmation(
    int ItemId,
    string BookingNumber,
    string Provider,
    string Status,
    decimal Price,
    string? ConfirmationDetails,
    int BookingId = 0, string? Currency = null, DateTime? BookingDate = null, string? FileName = null);

public sealed class BookingWriteDto
{
    public int? BookingId { get; init; }
    [Required, StringLength(100)] public string BookingNumber { get; init; } = "";
    [Required, StringLength(150)] public string Provider { get; init; } = "";
    [Range(typeof(decimal), "0", "999999999")] public decimal Price { get; init; }
    [Required, RegularExpression("^[A-Z]{3}$")] public string Currency { get; init; } = "EUR";
    [Required, RegularExpression("^(confirmed|pending|cancelled)$")] public string Status { get; init; } = "pending";
    [StringLength(2000)] public string? ConfirmationDetails { get; init; }
    [StringLength(255)] public string? FileName { get; init; }
    [MaxLength(5242880)] public byte[]? FileContent { get; init; }
    public bool RemoveFile { get; init; }
}



