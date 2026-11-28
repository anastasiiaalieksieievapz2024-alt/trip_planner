using Microsoft.AspNetCore.Authorization;

namespace Web_API.Authorization;

public enum TripOperation
{
    Read,
    Collaborate,
    Manage
}

public sealed record TripAccessRequirement(TripOperation Operation) : IAuthorizationRequirement;
