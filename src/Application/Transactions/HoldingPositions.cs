using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Reads the security legs of one holding as the holding walk takes them (ledger-check R3), for the position of an
/// entry (backdated-entries R12) and for a ledger replay (ledger-replay R16). Every query names the Tenant; the tenant
/// filter is not relied on, because a SystemAdmin has no Tenant. Called under the Account lock.
/// </summary>
internal static class HoldingPositions
{
    public static async Task<List<HoldingLeg>> ReadLegsAsync(
        IApplicationDbContext db,
        int tenantId,
        int accountId,
        int instrumentId,
        CancellationToken cancellationToken)
    {
        var rows = await (
                from leg in db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking()
                join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on leg.TransactionId equals transaction.Id
                where leg.TenantId == tenantId && transaction.TenantId == tenantId
                                               && leg.AccountId == accountId && leg.InstrumentId == instrumentId
                select new
                {
                    transaction.Id,
                    transaction.PublicId,
                    transaction.BookedAt,
                    transaction.Type,
                    Reversed = transaction.ReversedByTransactionId != null,
                    leg.Quantity,
                    leg.CostAmount
                })
            .ToListAsync(cancellationToken);
        return rows
            .Select(row => new HoldingLeg(row.Id, row.PublicId, row.BookedAt, row.Type, row.Reversed, row.Quantity, row.CostAmount))
            .ToList();
    }

    /// <summary>Backdated-entries R12: the position of the holding at the place of an entry booked at
    /// <paramref name="bookedAt"/>, which is not written yet.</summary>
    public static async Task<HoldingPosition> PositionAtAsync(
        IApplicationDbContext db,
        int tenantId,
        int accountId,
        int instrumentId,
        DateTimeOffset bookedAt,
        CancellationToken cancellationToken) =>
        HoldingWalk.PositionAt(await ReadLegsAsync(db, tenantId, accountId, instrumentId, cancellationToken), bookedAt);
}
