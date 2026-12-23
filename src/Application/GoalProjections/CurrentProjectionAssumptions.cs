using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>
/// Goal-projections R4, R5: the versions of the projection assumptions of a Tenant, from the rows, or the starting ones from the
/// constant for a Tenant that has none. Every query names the Tenant; the tenant filter is not relied on, because a SystemAdmin
/// has no Tenant.
/// </summary>
internal static class CurrentProjectionAssumptions
{
    /// <summary>R4: the version with the highest number.</summary>
    public static async Task<ProjectionAssumptionsVersion> ReadAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        await StoredCurrentAsync(db, tenantId, cancellationToken) ?? ProjectionAssumptionsVersion.Starting(tenantId);

    /// <summary>R5: the current version as a row, for a command that needs one. A Tenant that has none gets the starting
    /// assumptions as version 1, stored by the caller's save. The caller holds the lock on the Tenant.</summary>
    public static async Task<ProjectionAssumptionsVersion> ForWriteAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken)
    {
        if (await StoredCurrentAsync(db, tenantId, cancellationToken) is { } stored)
        {
            return stored;
        }

        var starting = ProjectionAssumptionsVersion.Starting(tenantId);
        db.ProjectionAssumptionsVersions.Add(starting);
        return starting;
    }

    /// <summary>The version with <paramref name="number"/>, or null when the Tenant has none.</summary>
    public static async Task<ProjectionAssumptionsVersion?> VersionAsync(
        IApplicationDbContext db, int tenantId, int number, CancellationToken cancellationToken) =>
        await Stored(db, tenantId).SingleOrDefaultAsync(row => row.Number == number, cancellationToken)
        ?? (number == ProjectionAssumptionsVersion.StartingNumber ? ProjectionAssumptionsVersion.Starting(tenantId) : null);

    private static Task<ProjectionAssumptionsVersion?> StoredCurrentAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        Stored(db, tenantId).OrderByDescending(row => row.Number).FirstOrDefaultAsync(cancellationToken);

    private static IQueryable<ProjectionAssumptionsVersion> Stored(IApplicationDbContext db, int tenantId) =>
        db.ProjectionAssumptionsVersions.IgnoreQueryFilters()
            .Include(row => row.Returns)
            .Where(row => row.TenantId == tenantId);
}
