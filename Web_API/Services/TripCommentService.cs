using System.Security.Claims;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Microsoft.EntityFrameworkCore;
using Web_API.Authorization;
using Web_API.Contracts;

namespace Web_API.Services;

public sealed class TripCommentService(KpzDbContext db, PlannerAccess access) : ITripCommentService
{
    public async Task<IReadOnlyList<TripCommentReadDto>?> GetCommentsAsync(
        ClaimsPrincipal user, int tripId, CancellationToken cancellationToken)
    {
        if (await access.FindTripAsync(user, tripId, TripOperation.Read, cancellationToken) is null) return null;

        return await db.TripComments.AsNoTracking()
            .Where(comment => comment.TripId == tripId)
            .OrderBy(comment => comment.CreatedAt).ThenBy(comment => comment.TripCommentId)
            .Select(comment => new TripCommentReadDto(comment.TripCommentId, comment.TripId,
                comment.UserId, comment.User.FullName, comment.Content, comment.CreatedAt, comment.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<TripCommentReadDto?> AddCommentAsync(
        ClaimsPrincipal user, int tripId, string content, CancellationToken cancellationToken)
    {
        var userId = await access.UserIdAsync(user, cancellationToken);
        if (await access.FindTripAsync(user, tripId, TripOperation.Read, cancellationToken) is null) return null;
        if (userId is null) throw new PlannerAccessDeniedException();

        var comment = new TripComment { TripId = tripId, UserId = userId.Value, Content = content.Trim() };
        db.TripComments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);
        return await ProjectComment(comment.TripCommentId, cancellationToken);
    }

    public async Task<TripCommentReadDto?> UpdateCommentAsync(
        ClaimsPrincipal user, int tripId, int commentId, string content, CancellationToken cancellationToken)
    {
        var userId = await access.UserIdAsync(user, cancellationToken);
        if (userId is null) return null;
        var comment = await db.TripComments.Include(item => item.Trip)
            .SingleOrDefaultAsync(item => item.TripId == tripId && item.TripCommentId == commentId, cancellationToken);
        if (comment is null || !await access.AllowsAsync(user, comment.Trip, TripOperation.Read)) return null;
        if (comment.UserId != userId && !await access.AllowsAsync(user, comment.Trip, TripOperation.Manage))
            throw new PlannerAccessDeniedException();

        comment.Content = content.Trim();
        comment.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await ProjectComment(commentId, cancellationToken);
    }

    public async Task<bool> DeleteCommentAsync(
        ClaimsPrincipal user, int tripId, int commentId, CancellationToken cancellationToken)
    {
        var userId = await access.UserIdAsync(user, cancellationToken);
        if (userId is null) return false;
        var comment = await db.TripComments.Include(item => item.Trip)
            .SingleOrDefaultAsync(item => item.TripId == tripId && item.TripCommentId == commentId, cancellationToken);
        if (comment is null || !await access.AllowsAsync(user, comment.Trip, TripOperation.Read)) return false;
        if (comment.UserId != userId && !await access.AllowsAsync(user, comment.Trip, TripOperation.Manage))
            throw new PlannerAccessDeniedException();

        db.TripComments.Remove(comment);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private Task<TripCommentReadDto?> ProjectComment(int commentId, CancellationToken cancellationToken) =>
        db.TripComments.AsNoTracking().Where(comment => comment.TripCommentId == commentId)
            .Select(comment => new TripCommentReadDto(comment.TripCommentId, comment.TripId,
                comment.UserId, comment.User.FullName, comment.Content, comment.CreatedAt, comment.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
}
