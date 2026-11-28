using System.Security.Claims;
using Web_API.Contracts;

namespace Web_API.Services;

public interface ITripCommentService
{
    Task<IReadOnlyList<TripCommentReadDto>?> GetCommentsAsync(ClaimsPrincipal user, int tripId, CancellationToken cancellationToken);
    Task<TripCommentReadDto?> AddCommentAsync(ClaimsPrincipal user, int tripId, string content, CancellationToken cancellationToken);
    Task<TripCommentReadDto?> UpdateCommentAsync(ClaimsPrincipal user, int tripId, int commentId, string content, CancellationToken cancellationToken);
    Task<bool> DeleteCommentAsync(ClaimsPrincipal user, int tripId, int commentId, CancellationToken cancellationToken);
}
