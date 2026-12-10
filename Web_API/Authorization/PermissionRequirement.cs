using Microsoft.AspNetCore.Authorization;

namespace Web_API.Authorization;

/// <summary>Вимагає визначений дозвіл або область дії OAuth у перевіреному токені доступу.</summary>
public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;


