using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.NetWorth;

/// <summary>
/// The scope of the funds under management series and of their movement (valuation-history R1, R4;
/// funds-under-management-report R1, R2): the Tenant the caller reads, and the Custodial accounts of the Customers in
/// the caller's scope now, whatever their status.
/// </summary>
internal static class FundsUnderManagementScope
{
    /// <summary>The Tenant named by <paramref name="tenantId"/> for a SystemAdmin, else the caller's own.</summary>
    public static async Task<Tenant> TenantAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (currentUser.Role == UserRole.SystemAdmin)
        {
            return await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.PublicId == tenantId, cancellationToken)
                   ?? throw new NotFoundException("Tenant", tenantId!);
        }

        var ownId = currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
        return await db.Tenants.AsNoTracking().IgnoreQueryFilters().SingleAsync(row => row.Id == ownId, cancellationToken);
    }

    /// <summary>A TenantAdmin and a SystemAdmin the firm, an Adviser the Customers assigned now, a Customer their own.</summary>
    public static IQueryable<Account> Accounts(IApplicationDbContext db, ICurrentUser currentUser, int tenantId) =>
        Accounts(db, tenantId, AccountScope.AssignedAdviserInternalId(currentUser), AccountScope.SelfCustomerId(currentUser));

    /// <summary>The firm: every Custodial account of the Tenant (funds-under-management-report R28).</summary>
    public static IQueryable<Account> Firm(IApplicationDbContext db, int tenantId) => Accounts(db, tenantId, null, null);

    private static IQueryable<Account> Accounts(IApplicationDbContext db, int tenantId, int? assignedAdviserId, int? selfCustomerId) =>
            from account in db.Accounts.IgnoreQueryFilters()
            join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
            where account.TenantId == tenantId
                  && account.CustodyMode == CustodyMode.Custodial
                  && (assignedAdviserId == null || customer.AdviserId == assignedAdviserId)
                  && (selfCustomerId == null || account.CustomerId == selfCustomerId)
            select account;
}
