using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R10: the units of a fund that an Account holds, and its redemptions that wait for their price.</summary>
internal sealed record UnitPosition(decimal Held, IReadOnlyList<WaitingRedemption> Waiting)
{
    public decimal Reserved => DealingRules.ReservedUnits(Waiting, Held);

    public decimal Available => Held - Reserved;
}

/// <summary>Fund-dealing R45: the units of a fund that the waiting redemptions of an Account reserve.</summary>
public sealed record ReservedUnitsDto(Guid ManagedFundId, string Symbol, decimal Units);

/// <summary>What the waiting instructions of an Account hold back (docs/features/fund-dealing.md R9, R10): cash for its
/// applications and units for its redemptions.</summary>
internal static class DealingReservations
{
    /// <summary>R9: the amount of the waiting applications of an Account.</summary>
    public static async Task<decimal> CashAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        await WaitingApplications(db).Where(row => row.AccountId == accountId)
            .SumAsync(row => row.RequestedAmount, cancellationToken) ?? 0m;

    /// <summary>R9: the same for each Account of <paramref name="accountIds"/>; one without a waiting application is
    /// missing.</summary>
    public static async Task<Dictionary<int, decimal>> CashAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> accountIds, CancellationToken cancellationToken) =>
        await WaitingApplications(db).Where(row => accountIds.Contains(row.AccountId))
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, Sum = group.Sum(row => row.RequestedAmount) })
            .ToDictionaryAsync(row => row.AccountId, row => row.Sum ?? 0m, cancellationToken);

    /// <summary>R10: what an Account holds of the unit <paramref name="unitId"/> of a fund, and what waits to be redeemed.</summary>
    public static async Task<UnitPosition> UnitsAsync(
        IApplicationDbContext db, int accountId, int fundId, int unitId, CancellationToken cancellationToken)
    {
        var held = await db.Holdings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.AccountId == accountId && row.InstrumentId == unitId)
            .Select(row => (decimal?)row.Quantity)
            .SingleOrDefaultAsync(cancellationToken) ?? 0m;
        var waiting = await WaitingRedemptions(db).Where(row => row.AccountId == accountId && row.ManagedFundId == fundId)
            .Select(row => new WaitingRedemption(row.Form!.Value, row.RequestedUnits))
            .ToListAsync(cancellationToken);
        return new UnitPosition(held, waiting);
    }

    /// <summary>R45: the reserved units of each Account of <paramref name="accountIds"/>, by the symbol of the fund. A fund of
    /// which nothing is reserved is not listed.</summary>
    public static async Task<ILookup<int, ReservedUnitsDto>> ReservedUnitsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> accountIds, CancellationToken cancellationToken)
    {
        var waiting = await (
                from row in WaitingRedemptions(db)
                join fund in db.ManagedFunds.IgnoreQueryFilters() on row.ManagedFundId equals fund.Id
                join unit in db.Instruments.IgnoreQueryFilters() on row.ManagedFundId equals unit.ManagedFundId
                where accountIds.Contains(row.AccountId)
                select new { row.AccountId, UnitId = unit.Id, FundId = fund.PublicId, unit.Symbol, Form = row.Form!.Value, row.RequestedUnits })
            .ToListAsync(cancellationToken);
        if (waiting.Count == 0)
        {
            return Array.Empty<ReservedUnitsDto>().ToLookup(_ => 0);
        }

        var holders = waiting.Select(row => row.AccountId).Distinct().ToList();
        var unitIds = waiting.Select(row => row.UnitId).Distinct().ToList();
        var held = await db.Holdings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => holders.Contains(row.AccountId) && unitIds.Contains(row.InstrumentId))
            .ToDictionaryAsync(row => (row.AccountId, row.InstrumentId), row => row.Quantity, cancellationToken);
        return waiting
            .GroupBy(row => new { row.AccountId, row.UnitId, row.FundId, row.Symbol })
            .Select(group => new
            {
                group.Key,
                Units = DealingRules.ReservedUnits(
                    group.Select(row => new WaitingRedemption(row.Form, row.RequestedUnits)),
                    held.GetValueOrDefault((group.Key.AccountId, group.Key.UnitId)))
            })
            .Where(row => row.Units > 0m)
            .OrderBy(row => row.Key.Symbol, StringComparer.Ordinal)
            .ToLookup(row => row.Key.AccountId, row => new ReservedUnitsDto(row.Key.FundId, row.Key.Symbol, row.Units));
    }

    private static IQueryable<DealingInstruction> WaitingApplications(IApplicationDbContext db) =>
        Waiting(db, DealingInstructionKind.Application);

    private static IQueryable<DealingInstruction> WaitingRedemptions(IApplicationDbContext db) =>
        Waiting(db, DealingInstructionKind.Redemption);

    private static IQueryable<DealingInstruction> Waiting(IApplicationDbContext db, DealingInstructionKind kind) =>
        db.DealingInstructions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Kind == kind && row.Status == DealingInstructionStatus.Waiting);
}
