using System.Security.Claims;

namespace Web_API.Authorization;

public static class PlannerClaims
{
    public static bool HasPermission(ClaimsPrincipal user, string permission) =>
        GetSubject(user) is not null && user.Claims
            .Where(claim => claim.Type is "permissions" or "scope")
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(permission, StringComparer.Ordinal);

    public static string? GetSubject(ClaimsPrincipal user)
    {
        var subject = user.FindFirst("sub")?.Value;
        return string.IsNullOrWhiteSpace(subject) ? null : subject;
    }
}


