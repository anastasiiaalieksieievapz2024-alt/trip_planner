using Kpz.Lab2.Data;
using Microsoft.EntityFrameworkCore;

namespace Web_API.Services;

public sealed class DemoTripImporter(KpzDbContext db)
{
    public async Task<int> ImportAsync(int ownerId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = 'TripPlanner.DemoImport',
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @result < 0 THROW 50000, 'Demo import lock timeout.', 1;
            """, ct);
        var existing = await db.Trips.Where(x => x.OwnerId == ownerId && x.DemoNumber != null)
            .Select(x => x.DemoNumber!.Value).ToListAsync(ct);
        var remaining = DemoTripCatalog.Trips.Where(x => !existing.Contains(x.Number)).ToArray();
        if (remaining.Length == 0) return 0;

        foreach (var demo in remaining)
            db.Trips.Add(DemoTripCatalog.Create(demo, ownerId));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return remaining.Length;
    }
}
