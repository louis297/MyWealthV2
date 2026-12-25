using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>The fund, and a row of the fund, that a route under <c>/tenants/{tenantId}/managed-funds/{fundId}</c> names
/// (docs/features/managed-funds.md R17, R18).</summary>
internal static class ManagedFundLookup
{
    /// <summary>The Tenant and its fund. An unknown Tenant, an unknown fund and a fund of another Tenant → 404.</summary>
    public static async Task<(Tenant Tenant, ManagedFund Fund)> FindAsync(
        IApplicationDbContext db, Guid tenantPublicId, Guid fundPublicId, CancellationToken cancellationToken)
    {
        var tenant = await ClientMoneyAccountLookup.TenantAsync(db, tenantPublicId, cancellationToken);
        var fund = await db.ManagedFunds.AsNoTracking()
                       .SingleOrDefaultAsync(row => row.TenantId == tenant.Id && row.PublicId == fundPublicId, cancellationToken)
                   ?? throw new NotFoundException("Managed fund", fundPublicId);
        return (tenant, fund);
    }

    /// <summary>The tracked bank account <paramref name="id"/> of the fund, else 404.</summary>
    public static async Task<ClientMoneyAccount> BankAccountAsync(
        IApplicationDbContext db, Guid tenantPublicId, Guid fundPublicId, Guid id, CancellationToken cancellationToken)
    {
        var (_, fund) = await FindAsync(db, tenantPublicId, fundPublicId, cancellationToken);
        return await db.ClientMoneyAccounts.SingleOrDefaultAsync(row => row.ManagedFundId == fund.Id && row.PublicId == id, cancellationToken)
               ?? throw new NotFoundException("Fund bank account", id);
    }

    /// <summary>The tracked safekeeping account <paramref name="id"/> of the fund, else 404.</summary>
    public static async Task<SafekeepingAccount> SafekeepingAccountAsync(
        IApplicationDbContext db, Guid tenantPublicId, Guid fundPublicId, Guid id, CancellationToken cancellationToken)
    {
        var (_, fund) = await FindAsync(db, tenantPublicId, fundPublicId, cancellationToken);
        return await db.SafekeepingAccounts.SingleOrDefaultAsync(row => row.ManagedFundId == fund.Id && row.PublicId == id, cancellationToken)
               ?? throw new NotFoundException("Fund safekeeping account", id);
    }
}
