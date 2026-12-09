using System.Security.Claims;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Web_API.Authorization;
using Web_API.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Web_API.Mappings;

namespace Web_API.Services;

/// <summary>Керує членством користувачів у поїздках і перевіряє права власника.</summary>
public sealed class TripMemberService(KpzDbContext db, PlannerAccess access) : ITripMemberService
{
    public async Task<PagedResult<TripMemberReadDto>?> GetMembersAsync(
        ClaimsPrincipal user, int tripId, TripMemberCollectionQuery query, CancellationToken cancellationToken)
    {
        if (await access.FindTripAsync(user, tripId, TripOperation.Collaborate, cancellationToken) is null)
            return null;

        IQueryable<TripMember> members = db.TripMembers.AsNoTracking()
            .Where(member => member.TripId == tripId);
        if (!string.IsNullOrWhiteSpace(query.Search))
            members = members.Where(member => member.User.FullName.Contains(query.Search) || member.User.Email.Contains(query.Search));
        if (!string.IsNullOrWhiteSpace(query.Role))
            members = members.Where(member => member.Role.Contains(query.Role));

        var totalCount = await members.CountAsync(cancellationToken);
        var descending = query.SortOrder == "desc";
        var orderedMembers = query.SortBy.ToLowerInvariant() switch
        {
            "email" => descending ? members.OrderByDescending(member => member.User.Email) : members.OrderBy(member => member.User.Email),
            "role" => descending ? members.OrderByDescending(member => member.Role) : members.OrderBy(member => member.Role),
            "joinedat" => descending ? members.OrderByDescending(member => member.JoinedAt) : members.OrderBy(member => member.JoinedAt),
            _ => descending ? members.OrderByDescending(member => member.User.FullName) : members.OrderBy(member => member.User.FullName)
        };
        var items = await orderedMembers.ThenBy(member => member.UserId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(member => new TripMemberReadDto(
                member.UserId, member.User.FullName, member.User.Email, member.Role, member.JoinedAt))
            .ToListAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize);
        return new PagedResult<TripMemberReadDto>(items, query.Page, query.PageSize, totalCount, totalPages);
    }

    public async Task<TripMemberMutationResult> AddMemberAsync(
        ClaimsPrincipal user, int tripId, AddTripMemberDto request, CancellationToken cancellationToken)
    {
        var trip = await access.FindTripAsync(user, tripId, TripOperation.Manage, cancellationToken);
        if (trip is null)
        {
            return new(TripMemberMutationStatus.TripNotFound, null);
        }

        var memberUser = await db.Users.SingleOrDefaultAsync(
            candidate => request.UserId != null ? candidate.UserId == request.UserId : candidate.Email == request.Email, cancellationToken);
        if (memberUser is null)
        {
            return new(TripMemberMutationStatus.UserNotFound, null);
        }

        var alreadyMember = trip.OwnerId == memberUser.UserId || await db.TripMembers.AnyAsync(
            member => member.TripId == tripId && member.UserId == memberUser.UserId, cancellationToken);
        if (alreadyMember)
        {
            return new(TripMemberMutationStatus.AlreadyMember, null);
        }

        var membership = new TripMember
        {
            TripId = tripId,
            UserId = memberUser.UserId,
            Role = request.Role == TripMemberRoles.Observer ? TripMemberRoles.Observer : TripMemberRoles.Participant
        };
        db.TripMembers.Add(membership);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return new(TripMemberMutationStatus.AlreadyMember, null);
        }

        membership.User = memberUser;
        return new(TripMemberMutationStatus.Added, DomainDtoMapper.ToReadDto(membership));
    }

    public async Task<bool> DeleteMemberAsync(
        ClaimsPrincipal user, int tripId, int userId, CancellationToken cancellationToken)
    {
        var trip = await access.FindTripAsync(user, tripId, TripOperation.Manage, cancellationToken);
        if (trip is null)
        {
            return false;
        }

        if (trip.OwnerId == userId) throw new PlannerAccessDeniedException();
        var membership = await db.TripMembers.SingleOrDefaultAsync(
            member => member.TripId == tripId && member.UserId == userId, cancellationToken);
        if (membership is null)
        {
            return false;
        }

        db.TripMembers.Remove(membership);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

}
