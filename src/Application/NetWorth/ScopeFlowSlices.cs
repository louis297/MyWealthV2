using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.NetWorth;

/// <summary>
/// The legs of a period of a set of accounts as the movement of funds under management counts them
/// (funds-under-management-report R6; fee-income-report R7): each account's legs of the period, and a leg booked before
/// the account's first stored day counts on that day, as in the performance of its Customer (customer-performance R10).
/// </summary>
internal static class ScopeFlowSlices
{
    /// <summary>The first day each account of <paramref name="accounts"/> has a stored valuation for.</summary>
    public static Task<Dictionary<int, DateOnly>> FirstStoredAsync(
        IApplicationDbContext db, int tenantId, IQueryable<Account> accounts, CancellationToken cancellationToken) =>
        (
            from row in db.StoredValuations.IgnoreQueryFilters()
            join account in accounts on row.AccountId equals account.Id
            where row.TenantId == tenantId
            group row by row.AccountId
            into grouped
            select new { AccountId = grouped.Key, First = grouped.Min(row => row.Date) })
        .ToDictionaryAsync(row => row.AccountId, row => row.First, cancellationToken);

    /// <summary>The slice of <paramref name="account"/> for the period from <paramref name="from"/> to
    /// <paramref name="to"/>, with <paramref name="firstStored"/> its first stored day.</summary>
    public static AccountFlowSlice Slice(Account account, DateOnly? firstStored, DateOnly from, DateOnly to) =>
        firstStored is { } first && first >= from && first <= to
            ? new AccountFlowSlice(account, first, to, true)
            : new AccountFlowSlice(account, from, to, false);
}
