using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.AdvisoryFees.Accruals;

/// <summary>Advisory-fee-accrual R25, advisory-fee-collection R26: the sum of each account's advisory fee accrual rows
/// that no charge has billed and that may still be billed: not a day on or before the latest completed closure (R6).
/// It is what the next charges will be made of.</summary>
internal static class AccruedAdvisoryFee
{
    public static async Task<Dictionary<int, decimal>> UncollectedAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> accountIds,
        CancellationToken cancellationToken)
    {
        if (accountIds.Count == 0)
        {
            return [];
        }

        var rows = await db.AdvisoryFeeAccruals.AsNoTracking()
            .Where(row => accountIds.Contains(row.AccountId) && row.AdvisoryFeeChargeId == null)
            .Select(row => new { row.AccountId, row.Date, row.Amount })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return [];
        }

        var tenantIds = await db.Accounts.AsNoTracking()
            .Where(account => accountIds.Contains(account.Id))
            .Select(account => new { account.Id, account.TenantId })
            .ToDictionaryAsync(account => account.Id, account => account.TenantId, cancellationToken);
        var closedOn = new Dictionary<int, DateOnly>();
        foreach (var group in tenantIds.GroupBy(pair => pair.Value))
        {
            var closures = await ValuationDays.LastClosuresAsync(db, group.Key, group.Select(pair => pair.Key).ToList(), cancellationToken);
            foreach (var (accountId, completedAt) in closures)
            {
                if (completedAt is { } at)
                {
                    closedOn[accountId] = LedgerDay.Of(at);
                }
            }
        }

        return rows
            .Where(row => !closedOn.TryGetValue(row.AccountId, out var closed) || row.Date > closed)
            .GroupBy(row => row.AccountId)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.Amount));
    }
}
