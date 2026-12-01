using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Application.PeriodClose;

/// <summary>
/// Closed-day-market-data R3, R5, R8: the close date changes of one Tenant, read once, and the instant each closed day is
/// closed since. A read of a price or a rate as of a closed day passes <see cref="StoredBefore"/> to the stores, which
/// then leave out the rows stored at or after it. A day that is not closed has no cut, and is read as before.
/// </summary>
public sealed class ClosedDayCut
{
    private readonly IReadOnlyList<(DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt)> changes;

    private ClosedDayCut(IReadOnlyList<(DateOnly? ClosedThroughAfter, DateTimeOffset ChangedAt)> changes) =>
        this.changes = changes;

    /// <summary>
    /// R6, R8: the changes of <paramref name="tenantId"/>, the Tenant of what is read, oldest first. The caller reads them
    /// where it reads the close date: inside its database transaction, after the lock it takes on the Tenant row.
    /// </summary>
    public static async Task<ClosedDayCut> ReadAsync(IApplicationDbContext db, int tenantId, CancellationToken cancellationToken)
    {
        var rows = await db.CloseDateChanges.IgnoreQueryFilters().AsNoTracking()
            .Where(change => change.TenantId == tenantId)
            .OrderBy(change => change.ChangedAt)
            .ThenBy(change => change.Id)
            .Select(change => new { change.ClosedThroughAfter, change.ChangedAt })
            .ToListAsync(cancellationToken);
        return new ClosedDayCut(rows.Select(row => (row.ClosedThroughAfter, row.ChangedAt)).ToList());
    }

    /// <summary>R3, R5: the instant <paramref name="day"/> is closed since, or none when it is not closed.</summary>
    public DateTimeOffset? StoredBefore(DateOnly day) => ClosedPeriod.ClosedSince(changes, day);
}
