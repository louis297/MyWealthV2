using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.Custody;

/// <summary>
/// Managed funds R16: the pool a Custodial account, a bank account row or a safekeeping account row belongs to: the
/// Tenant and the managed fund, or no fund for the Customers' pool. Two things are in one pool when both are equal. It is
/// derived, not stored.
/// </summary>
public sealed record CustodyPool(int TenantId, int? ManagedFundId)
{
    /// <summary>The pool of every Custodial account of a Customer of the Tenant.</summary>
    public static CustodyPool OfCustomers(int tenantId) => new(tenantId, null);

    /// <summary>The pool of a Custodial account; null for an External account, which is in none.</summary>
    public static CustodyPool? Of(Account account) =>
        account.CustodyMode == CustodyMode.Custodial ? new CustodyPool(account.TenantId, account.ManagedFundId) : null;

    public static CustodyPool Of(ClientMoneyAccount account) => new(account.TenantId, account.ManagedFundId);

    public static CustodyPool Of(SafekeepingAccount account) => new(account.TenantId, account.ManagedFundId);
}
