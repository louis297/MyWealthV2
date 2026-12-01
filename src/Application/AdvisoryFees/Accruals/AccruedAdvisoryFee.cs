using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.AdvisoryFees.Accruals;

/// <summary>Advisory-fee-accrual R25: the sum of each account's advisory fee accrual rows that no posting has collected.
/// No posting collects one in this slice, so it is every row (R31, R32).</summary>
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

        return await db.AdvisoryFeeAccruals.AsNoTracking()
            .Where(row => accountIds.Contains(row.AccountId))
            .GroupBy(row => row.AccountId)
            .Select(group => new { AccountId = group.Key, Sum = group.Sum(row => row.Amount) })
            .ToDictionaryAsync(row => row.AccountId, row => row.Sum, cancellationToken);
    }
}
