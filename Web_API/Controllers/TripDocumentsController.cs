using System.ComponentModel.DataAnnotations;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web_API.Authorization;
using Web_API.Validation;

namespace Web_API.Controllers;

[ApiController]
[Route("api/trips/{tripId:int}/documents")]
[Authorize(Policy = AuthorizationPolicies.ReadTrips)]
public sealed class TripDocumentsController(KpzDbContext db, PlannerAccess access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TripDocumentReadDto>>> List(int tripId, CancellationToken ct)
    {
        if (!await CanCollaborate(tripId, ct)) return NotFound();
        return await db.TripDocuments.AsNoTracking().Where(x => x.TripId == tripId)
            .OrderBy(x => x.DocumentId)
            .Select(x => new TripDocumentReadDto(x.DocumentId, x.DocumentName, x.DocumentType,
                x.IsRequired, x.IsReady, x.ExpirationDate, x.FileName))
            .ToListAsync(ct);
    }

    [HttpPost]
    public async Task<ActionResult<TripDocumentReadDto>> Create(int tripId, TripDocumentWriteDto request, CancellationToken ct)
    {
        if (!await CanCollaborate(tripId, ct)) return NotFound();
        var document = new TripDocument { TripId = tripId, DocumentName = "", DocumentType = "", FilePath = "" };
        Apply(request, document);
        db.TripDocuments.Add(document);
        await db.SaveChangesAsync(ct);
        return Ok(ToReadDto(document));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TripDocumentReadDto>> Update(int tripId, int id, TripDocumentWriteDto request, CancellationToken ct)
    {
        if (!await CanCollaborate(tripId, ct)) return NotFound();
        var document = await db.TripDocuments.SingleOrDefaultAsync(x => x.TripId == tripId && x.DocumentId == id, ct);
        if (document is null) return NotFound();
        Apply(request, document);
        await db.SaveChangesAsync(ct);
        return Ok(ToReadDto(document));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int tripId, int id, CancellationToken ct)
    {
        if (!await CanCollaborate(tripId, ct)) return NotFound();
        var affected = await db.TripDocuments.Where(x => x.TripId == tripId && x.DocumentId == id)
            .ExecuteDeleteAsync(ct);
        return affected == 0 ? NotFound() : NoContent();
    }

    [HttpGet("{id:int}/file")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "application/octet-stream")]
    public async Task<IActionResult> Download(int tripId, int id, CancellationToken ct)
    {
        if (!await CanCollaborate(tripId, ct)) return NotFound();
        var file = await db.TripDocuments.AsNoTracking().Where(x => x.TripId == tripId && x.DocumentId == id)
            .Select(x => new { x.FileContent, x.FileName }).SingleOrDefaultAsync(ct);
        return file?.FileContent is { } data ? File(data, "application/octet-stream", file.FileName ?? "document") : NotFound();
    }

    [HttpGet("~/api/trips/{tripId:int}/bookings/{id:int}/file")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "application/octet-stream")]
    public async Task<IActionResult> DownloadBooking(int tripId, int id, CancellationToken ct)
    {
        if (!await CanCollaborate(tripId, ct)) return NotFound();
        var file = await db.Bookings.AsNoTracking().Where(x => x.Item.TripId == tripId && x.BookingId == id)
            .Select(x => new { x.FileContent, x.FileName }).SingleOrDefaultAsync(ct);
        return file?.FileContent is { } data ? File(data, "application/octet-stream", file.FileName ?? "confirmation") : NotFound();
    }

    [HttpDelete("~/api/trips/{tripId:int}/bookings/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteBooking(int tripId, int id, CancellationToken ct)
    {
        if (!await CanCollaborate(tripId, ct)) return NotFound();
        var affected = await db.Bookings.Where(x => x.Item.TripId == tripId && x.BookingId == id).ExecuteDeleteAsync(ct);
        return affected == 0 ? NotFound() : NoContent();
    }

    private async Task<bool> CanCollaborate(int tripId, CancellationToken ct) =>
        await access.FindTripAsync(User, tripId, TripOperation.Collaborate, ct) is not null;

    private static void Apply(TripDocumentWriteDto source, TripDocument target)
    {
        target.DocumentName = source.Name.Trim();
        target.DocumentType = source.Category.Trim();
        target.IsRequired = source.Required;
        target.IsReady = source.Ready;
        target.ExpirationDate = source.ExpiresOn;
        if (source.RemoveFile || source.FileContent is { Length: > 0 })
        {
            target.FileName = source.RemoveFile ? null : source.FileName ?? "document";
            target.FileContent = source.RemoveFile ? null : source.FileContent;
        }
    }

    private static TripDocumentReadDto ToReadDto(TripDocument document) => new(document.DocumentId,
        document.DocumentName, document.DocumentType, document.IsRequired, document.IsReady,
        document.ExpirationDate, document.FileName);
}

public sealed record TripDocumentReadDto(int Id, string Name, string Category, bool Required,
    bool Ready, DateOnly? ExpiresOn, string? FileName);

public sealed class TripDocumentWriteDto
{
    [Required, NotWhiteSpace, StringLength(200)] public string Name { get; init; } = "";
    [Required, NotWhiteSpace, StringLength(50)] public string Category { get; init; } = "";
    public bool Required { get; init; }
    public bool Ready { get; init; }
    public DateOnly? ExpiresOn { get; init; }
    [StringLength(255)] public string? FileName { get; init; }
    [MaxLength(5242880)] public byte[]? FileContent { get; init; }
    public bool RemoveFile { get; init; }
}
