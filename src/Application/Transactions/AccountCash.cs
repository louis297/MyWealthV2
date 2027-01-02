using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Withdrawals R35, orders R39, fund-dealing R9, advisory-fee-collection R15, R16: an Account's cash balance, the cash
/// reserved for its open withdrawals, its live buy orders and its waiting applications, its unpaid advisory fee, and what is
/// available. Writes read it under the Account lock (R22, R36). An order stores what it reserves now, 0 when it is not live,
/// so the orders' part is a plain sum.
/// </summary>
internal static class AccountCash
{
    private static readonly WithdrawalStatus[] Open =
        Enum.GetValues<WithdrawalStatus>().Where(Withdrawal.IsOpenStatus).ToArray();

    public static Task<decimal> SumAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        TransactionCash.SumAsync(db, accountId, cancellationToken);

    public static async Task<decimal> ReservedAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken)
    {
        var withdrawals = await db.Withdrawals
            .Where(row => row.AccountId == accountId && Open.Contains(row.Status))
            .SumAsync(row => (decimal?)row.Amount, cancellationToken) ?? 0m;
        var orders = await db.Orders
            .Where(row => row.AccountId == accountId)
            .SumAsync(row => (decimal?)row.ReservedCash, cancellationToken) ?? 0m;
        return withdrawals + orders + await DealingReservations.CashAsync(db, accountId, cancellationToken);
    }

    /// <summary>Orders R36, trade-settlement R30: the reserved cash that a trade of <paramref name="orderId"/> must leave, without
    /// what that order reserves, which is worked out again for a fill. The broker has done the trade, so of what a fund owes only
    /// what is being paid counts.</summary>
    public static async Task<decimal> ReservedExceptOrderAsync(
        IApplicationDbContext db,
        int accountId,
        int orderId,
        CancellationToken cancellationToken)
    {
        var withdrawals = await db.Withdrawals
            .Where(row => row.AccountId == accountId && Open.Contains(row.Status))
            .SumAsync(row => (decimal?)row.Amount, cancellationToken) ?? 0m;
        var orders = await db.Orders
            .Where(row => row.AccountId == accountId && row.Id != orderId)
            .SumAsync(row => (decimal?)row.ReservedCash, cancellationToken) ?? 0m;
        return withdrawals + orders + await DealingReservations.CommittedCashAsync(db, accountId, cancellationToken);
    }

    /// <summary>Advisory-fee-collection R16: the cash balance minus reserved cash minus the unpaid advisory fee; it may
    /// be below 0.</summary>
    public static async Task<decimal> AvailableAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        AvailableCash.Of(
            await SumAsync(db, accountId, cancellationToken),
            await ReservedAsync(db, accountId, cancellationToken),
            await UnpaidAdvisoryFeeAsync(db, accountId, cancellationToken));

    /// <summary>Advisory-fee-collection R15: the sum of the unpaid parts of the Account's advisory fee charges; 0 on an
    /// External account and on an Account with no charge.</summary>
    public static async Task<decimal> UnpaidAdvisoryFeeAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        await db.AdvisoryFeeCharges
            .Where(charge => charge.AccountId == accountId && charge.CollectedAmount + charge.WaivedAmount < charge.Amount)
            .SumAsync(charge => (decimal?)(charge.Amount - charge.CollectedAmount - charge.WaivedAmount), cancellationToken) ?? 0m;

    /// <summary>The unpaid advisory fee of each Account in <paramref name="accountIds"/>; an Account without one is
    /// missing.</summary>
    public static async Task<Dictionary<int, decimal>> UnpaidAdvisoryFeeAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> accountIds,
        CancellationToken cancellationToken) =>
        accountIds.Count == 0
            ? []
            : await db.AdvisoryFeeCharges.AsNoTracking()
                .Where(charge => accountIds.Contains(charge.AccountId)
                                 && charge.CollectedAmount + charge.WaivedAmount < charge.Amount)
                .GroupBy(charge => charge.AccountId)
                .Select(group => new
                {
                    AccountId = group.Key,
                    Sum = group.Sum(charge => charge.Amount - charge.CollectedAmount - charge.WaivedAmount)
                })
                .ToDictionaryAsync(row => row.AccountId, row => row.Sum, cancellationToken);

    /// <summary>
    /// Orders R44, fund-dealing R30: the unsettled cash of an Account: the sum, over its posted sell fills that are not settled,
    /// of the fill's net cash on the Account when that is above 0, and the money of its redemptions that the fund's payment has not
    /// brought yet. The cash of an unsettled buy is not netted against it.
    /// </summary>
    public static async Task<decimal> UnsettledAsync(IApplicationDbContext db, int accountId, CancellationToken cancellationToken) =>
        (await UnsettledAsync(db, [accountId], cancellationToken)).GetValueOrDefault(accountId);

    /// <summary>Unsettled cash of each Account in <paramref name="accountIds"/>; an Account without any is missing.</summary>
    public static async Task<Dictionary<int, decimal>> UnsettledAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> accountIds,
        CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        var unsettled = await (
                from fill in db.OrderFills.AsNoTracking()
                join order in db.Orders.AsNoTracking() on fill.OrderId equals order.Id
                where accountIds.Contains(order.AccountId)
                      && order.Side == OrderSide.Sell
                      // Trade-settlement R33: a broken sell that could not be reversed still counts.
                      && (fill.Status == OrderFillStatus.Posted
                          || (fill.Status == OrderFillStatus.Broken && fill.BreakOutcome == FillBreakOutcome.NotApplied))
                      && fill.SettledAt == null
                      && fill.NetCash > 0
                group fill by order.AccountId
                into grouped
                select new { AccountId = grouped.Key, Sum = grouped.Sum(fill => fill.NetCash!.Value) })
                .ToDictionaryAsync(row => row.AccountId, row => row.Sum, cancellationToken);
        foreach (var (accountId, amount) in await DealingReservations.UnsettledAsync(db, accountIds, cancellationToken))
        {
            unsettled[accountId] = unsettled.GetValueOrDefault(accountId) + amount;
        }

        return unsettled;
    }

    /// <summary>Reserved cash of each Account in <paramref name="accountIds"/>; an Account without one is missing.</summary>
    public static async Task<Dictionary<int, decimal>> ReservedAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> accountIds,
        CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        var reserved = await db.Withdrawals.AsNoTracking()
            .Where(row => accountIds.Contains(row.AccountId) && Open.Contains(row.Status))
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, Sum = group.Sum(row => row.Amount) })
            .ToDictionaryAsync(row => row.AccountId, row => row.Sum, cancellationToken);
        var orders = await db.Orders.AsNoTracking()
            .Where(row => accountIds.Contains(row.AccountId) && row.ReservedCash > 0)
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, Sum = group.Sum(row => row.ReservedCash) })
            .ToListAsync(cancellationToken);
        foreach (var order in orders)
        {
            reserved[order.AccountId] = reserved.GetValueOrDefault(order.AccountId) + order.Sum;
        }

        foreach (var (accountId, amount) in await DealingReservations.CashAsync(db, accountIds, cancellationToken))
        {
            reserved[accountId] = reserved.GetValueOrDefault(accountId) + amount;
        }

        return reserved;
    }
}
