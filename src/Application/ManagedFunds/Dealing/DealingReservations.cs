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

/// <summary>What dealing holds back on an Account (docs/features/fund-dealing.md R9, R10, R25): on one of a Customer, cash for its
/// waiting applications and units for its waiting redemptions; on one of a fund, the cash of the redemptions and the
/// compensations that it owes.</summary>
internal static class DealingReservations
{
    /// <summary>R12, R30: the money of the dealt redemptions and of the compensations (fund-pricing-errors R28) of each Account that
    /// has not arrived in the Customers' bank account; an Account without any is missing.</summary>
    public static async Task<Dictionary<int, decimal>> UnsettledAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> accountIds, CancellationToken cancellationToken)
    {
        var unsettled = await UnsettledRedemptionsAsync(db, accountIds, cancellationToken);
        foreach (var (accountId, amount) in await UnsettledCompensationsAsync(db, accountIds, cancellationToken))
        {
            unsettled[accountId] = unsettled.GetValueOrDefault(accountId) + amount;
        }

        return unsettled;
    }

    /// <summary>Fund-pricing-errors R28: the part of <see cref="UnsettledAsync"/> that is compensations.</summary>
    public static Task<Dictionary<int, decimal>> UnsettledCompensationsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> accountIds, CancellationToken cancellationToken) =>
        db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => accountIds.Contains(row.AccountId) && row.Remedy == CompensationRemedy.Payment
                          && !db.DealingSettlements.IgnoreQueryFilters()
                              .Any(settlement => settlement.Id == row.DealingSettlementId && settlement.ReceivedAt != null))
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, Sum = group.Sum(row => row.Amount!.Value) })
            .ToDictionaryAsync(row => row.AccountId, row => row.Sum, cancellationToken);

    /// <summary>R30: the part of <see cref="UnsettledAsync"/> that is redemptions.</summary>
    public static Task<Dictionary<int, decimal>> UnsettledRedemptionsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> accountIds, CancellationToken cancellationToken) =>
        db.DealingInstructions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => accountIds.Contains(row.AccountId) && row.Kind == DealingInstructionKind.Redemption
                          && row.Status == DealingInstructionStatus.Dealt && row.Amount > 0m
                          && !db.DealingSettlements.IgnoreQueryFilters()
                              .Any(settlement => settlement.Id == row.DealingSettlementId && settlement.ReceivedAt != null))
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, Sum = group.Sum(row => row.Amount!.Value) })
            .ToDictionaryAsync(row => row.AccountId, row => row.Sum, cancellationToken);

    /// <summary>R9, R25, fund-charges R26: the reserved cash of an Account.</summary>
    public static async Task<decimal> CashAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        (await CashAsync(db, [accountId], cancellationToken)).GetValueOrDefault(accountId);

    /// <summary>R9, R25: the same for each Account of <paramref name="accountIds"/>; one with nothing reserved is
    /// missing.</summary>
    public static async Task<Dictionary<int, decimal>> CashAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> accountIds, CancellationToken cancellationToken)
    {
        var reserved = await WaitingApplications(db).Where(row => accountIds.Contains(row.AccountId))
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, Sum = group.Sum(row => row.RequestedAmount) })
            .ToDictionaryAsync(row => row.AccountId, row => row.Sum ?? 0m, cancellationToken);

        // R25: from the moment the settlement is stored until its payment is posted on the fund's account.
        var owed = await (
                from settlement in db.DealingSettlements.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { FundId = (int?)settlement.ManagedFundId, settlement.Currency }
                    equals new { FundId = account.ManagedFundId, account.Currency }
                where accountIds.Contains(account.Id) && settlement.Direction != DealingDirection.Applications && settlement.PaidAt == null
                group settlement by account.Id
                into grouped
                select new { AccountId = grouped.Key, Sum = grouped.Sum(row => row.Amount) })
            .ToListAsync(cancellationToken);
        foreach (var row in owed)
        {
            reserved[row.AccountId] = reserved.GetValueOrDefault(row.AccountId) + row.Sum;
        }

        // Fund-charges R26: only a payment that was started, until its Fee is posted.
        var charges = await (
                from payment in db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { FundId = (int?)payment.ManagedFundId, payment.Currency }
                    equals new { FundId = account.ManagedFundId, account.Currency }
                where accountIds.Contains(account.Id) && payment.Status == FundChargePaymentStatus.AwaitingPayment
                group payment by account.Id
                into grouped
                select new { AccountId = grouped.Key, Sum = grouped.Sum(row => row.Amount) })
            .ToListAsync(cancellationToken);
        foreach (var row in charges)
        {
            reserved[row.AccountId] = reserved.GetValueOrDefault(row.AccountId) + row.Sum;
        }

        // Fund-tax R28: what the fund owes Inland Revenue, from the day the tax is applied until the payments that settle it are posted.
        var tax = await (
                from quarter in db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
                join fund in db.ManagedFunds.IgnoreQueryFilters() on quarter.ManagedFundId equals fund.Id
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { FundId = (int?)fund.Id, Currency = fund.BaseCurrency } equals new { FundId = account.ManagedFundId, account.Currency }
                where accountIds.Contains(account.Id) && quarter.PaymentStatus == FundTaxPaymentStatus.Due && quarter.TaxPayable > 0m
                group quarter by account.Id
                into grouped
                select new { AccountId = grouped.Key, Sum = grouped.Sum(row => row.TaxPayable!.Value - row.PaidAmount) })
            .ToListAsync(cancellationToken);
        foreach (var row in tax)
        {
            reserved[row.AccountId] = reserved.GetValueOrDefault(row.AccountId) + row.Sum;
        }

        return reserved;
    }

    /// <summary>Orders R36, trade-settlement R30: the part of <see cref="CashAsync(IApplicationDbContext, int, CancellationToken)"/>
    /// that a trade the broker has done must leave: the waiting applications and, on an account of a fund, its redemptions, its
    /// compensations and its fund charges that are being paid. What the fund owes and is not paying yet does not stop the
    /// trade.</summary>
    public static async Task<decimal> CommittedCashAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken)
    {
        var applications = await WaitingApplications(db).Where(row => row.AccountId == accountId)
            .SumAsync(row => row.RequestedAmount, cancellationToken) ?? 0m;
        var settlements = await (
                from settlement in db.DealingSettlements.IgnoreQueryFilters()
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { FundId = (int?)settlement.ManagedFundId, settlement.Currency }
                    equals new { FundId = account.ManagedFundId, account.Currency }
                where account.Id == accountId && settlement.Direction != DealingDirection.Applications
                      && settlement.Status == DealingSettlementStatus.AwaitingPayment
                select (decimal?)settlement.Amount)
            .SumAsync(cancellationToken) ?? 0m;
        var charges = await (
                from payment in db.FundChargePayments.IgnoreQueryFilters()
                join account in db.Accounts.IgnoreQueryFilters()
                    on new { FundId = (int?)payment.ManagedFundId, payment.Currency }
                    equals new { FundId = account.ManagedFundId, account.Currency }
                where account.Id == accountId && payment.Status == FundChargePaymentStatus.AwaitingPayment
                select (decimal?)payment.Amount)
            .SumAsync(cancellationToken) ?? 0m;
        return applications + settlements + charges;
    }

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

    /// <summary>R36: whether an application or a redemption of the Account waits for its price.</summary>
    public static Task<bool> HasWaitingAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        db.DealingInstructions.IgnoreQueryFilters()
            .AnyAsync(row => row.AccountId == accountId && row.Status == DealingInstructionStatus.Waiting, cancellationToken);

    /// <summary>R36: whether the Account has a part in a managed fund: units, or an application that waits for them.</summary>
    public static async Task<bool> HasUnitsOrApplicationAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        await db.Holdings.IgnoreQueryFilters().AnyAsync(
            row => row.AccountId == accountId
                   && db.Instruments.IgnoreQueryFilters().Any(unit => unit.Id == row.InstrumentId && unit.ManagedFundId != null),
            cancellationToken)
        || await WaitingApplications(db).AnyAsync(row => row.AccountId == accountId, cancellationToken);

    private static IQueryable<DealingInstruction> WaitingApplications(IApplicationDbContext db) =>
        Waiting(db, DealingInstructionKind.Application);

    private static IQueryable<DealingInstruction> WaitingRedemptions(IApplicationDbContext db) =>
        Waiting(db, DealingInstructionKind.Redemption);

    private static IQueryable<DealingInstruction> Waiting(IApplicationDbContext db, DealingInstructionKind kind) =>
        db.DealingInstructions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Kind == kind && row.Status == DealingInstructionStatus.Waiting);
}
