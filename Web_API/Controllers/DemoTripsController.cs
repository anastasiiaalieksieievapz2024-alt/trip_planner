using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web_API.Authorization;
using Web_API.Services;

namespace Web_API.Controllers;

[ApiController]
[Route("api/trips/demo")]
[Authorize(Policy = AuthorizationPolicies.ReadTrips)]
[Authorize(Policy = AuthorizationPolicies.CreateTrips)]
[Authorize(Policy = AuthorizationPolicies.CreateRoutes)]
public sealed class DemoTripsController(DemoTripImporter importer, PlannerAccess access) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<DemoTripImportResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DemoTripImportResult>> Import(CancellationToken ct)
    {
        if (await access.UserIdAsync(User, ct) is not int ownerId)
            return Problem("Спочатку прив’яжіть обліковий запис Auth0 до користувача планувальника.", statusCode: 403);

        var imported = await importer.ImportAsync(ownerId, ct);
        return Ok(new DemoTripImportResult(imported));
    }
}

public sealed record DemoTripImportResult(int Imported);
