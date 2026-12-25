using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Accounts;

/// <summary>
/// Managed-funds R16, R33: what hangs on a bank account or a safekeeping account belongs to its custody pool. A route names
/// the account of the Customers' pool by one field and the account of a fund by another, and takes exactly one of the two.
/// </summary>
internal static class PoolRecords
{
    /// <summary>The message at the fund's field when a body or a filter has both.</summary>
    public static string NotBoth(string customersField, string fundField) => $"Send {customersField} or {fundField}, not both.";

    public static readonly string NotBothBanks = NotBoth("clientMoneyAccountId", "fundBankAccountId");

    public static readonly string NotBothSafekeeping = NotBoth("safekeepingAccountId", "fundSafekeepingAccountId");

    /// <summary>The Custodial accounts of <paramref name="pool"/>, whatever their status and currency.</summary>
    public static IQueryable<Account> CustodialIn(this IQueryable<Account> accounts, CustodyPool pool)
    {
        var (tenantId, fundId) = pool;
        return accounts.Where(account =>
            account.TenantId == tenantId && account.ManagedFundId == fundId && account.CustodyMode == CustodyMode.Custodial);
    }

    /// <summary>The client money account <paramref name="clientMoneyAccountId"/>, or the fund bank account
    /// <paramref name="fundBankAccountId"/>. An id of the other kind names nothing.</summary>
    public static IQueryable<ClientMoneyAccount> Named(
        this IQueryable<ClientMoneyAccount> rows, Guid? clientMoneyAccountId, Guid? fundBankAccountId) =>
        fundBankAccountId is { } ofFund
            ? rows.Where(row => row.ManagedFundId != null && row.PublicId == ofFund)
            : rows.Where(row => row.ManagedFundId == null && row.PublicId == clientMoneyAccountId);

    /// <summary>The safekeeping account <paramref name="safekeepingAccountId"/>, or the fund safekeeping account
    /// <paramref name="fundSafekeepingAccountId"/>, as above.</summary>
    public static IQueryable<SafekeepingAccount> Named(
        this IQueryable<SafekeepingAccount> rows, Guid? safekeepingAccountId, Guid? fundSafekeepingAccountId) =>
        fundSafekeepingAccountId is { } ofFund
            ? rows.Where(row => row.ManagedFundId != null && row.PublicId == ofFund)
            : rows.Where(row => row.ManagedFundId == null && row.PublicId == safekeepingAccountId);

    /// <summary>The funds an item names by <c>managedFundId</c> and <c>managedFundName</c>, by internal id.</summary>
    public static Task<Dictionary<int, PoolFund>> FundsAsync(
        IApplicationDbContext db, IEnumerable<int?> fundIds, CancellationToken cancellationToken)
    {
        var ids = fundIds.OfType<int>().Distinct().ToList();
        return ids.Count == 0
            ? Task.FromResult(new Dictionary<int, PoolFund>())
            : db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                .Where(fund => ids.Contains(fund.Id))
                .ToDictionaryAsync(fund => fund.Id, fund => new PoolFund(fund.PublicId, fund.Name), cancellationToken);
    }
}

/// <summary>The managed fund of a pool as an item names it.</summary>
internal sealed record PoolFund(Guid Id, string Name);
