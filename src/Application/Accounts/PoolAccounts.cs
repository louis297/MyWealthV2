using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Accounts;

/// <summary>
/// Managed funds R19 (docs/features/managed-funds.md §4.4): the bank account and the safekeeping account of a custody pool.
/// For the Customers' pool they are the Tenant's active client money account and its active safekeeping account; for the
/// pool of a fund, the fund's own. A pool has at most one active of each per currency.
/// </summary>
internal static class PoolAccounts
{
    /// <summary>The bank account of <paramref name="account"/> in <paramref name="currency"/>; null when its pool has no
    /// active one, and for an External account, which is in no pool.</summary>
    public static async Task<ClientMoneyAccount?> BankAccountAsync(
        IApplicationDbContext db, Account account, string currency, CancellationToken cancellationToken) =>
        CustodyPool.Of(account) is { } pool ? await BankAccountAsync(db, pool, currency, cancellationToken) : null;

    /// <summary>The safekeeping account of <paramref name="account"/> for an Instrument quoted in
    /// <paramref name="quoteCurrency"/>; null as above.</summary>
    public static async Task<SafekeepingAccount?> SafekeepingAccountAsync(
        IApplicationDbContext db, Account account, string quoteCurrency, CancellationToken cancellationToken) =>
        CustodyPool.Of(account) is { } pool ? await SafekeepingAccountAsync(db, pool, quoteCurrency, cancellationToken) : null;

    /// <summary>The active bank account of <paramref name="pool"/> in <paramref name="currency"/>, or null.</summary>
    public static Task<ClientMoneyAccount?> BankAccountAsync(
        IApplicationDbContext db, CustodyPool pool, string currency, CancellationToken cancellationToken)
    {
        var code = currency.Trim().ToUpperInvariant();
        return db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(
                row => row.TenantId == pool.TenantId && row.ManagedFundId == pool.ManagedFundId && row.IsActive && row.Currency == code,
                cancellationToken);
    }

    /// <summary>The active safekeeping account of <paramref name="pool"/> for the securities quoted in
    /// <paramref name="quoteCurrency"/>, or null. Having none never refuses an order (in-kind-transfers R46).</summary>
    public static Task<SafekeepingAccount?> SafekeepingAccountAsync(
        IApplicationDbContext db, CustodyPool pool, string quoteCurrency, CancellationToken cancellationToken)
    {
        var code = quoteCurrency.Trim().ToUpperInvariant();
        return db.SafekeepingAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(
                row => row.TenantId == pool.TenantId && row.ManagedFundId == pool.ManagedFundId && row.IsActive && row.Currency == code,
                cancellationToken);
    }
}
