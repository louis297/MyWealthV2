using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Accounts;

internal static class AccountScope
{
    public static int? AssignedAdviserInternalId(ICurrentUser currentUser) =>
        currentUser.Role == UserRole.Adviser ? currentUser.Person?.Id : null;

    /// <summary>
    /// Null when the caller is not a Customer. A Customer is limited to this person id
    /// (0 when the person is missing, which matches no account).
    /// </summary>
    public static int? SelfCustomerId(ICurrentUser currentUser) =>
        currentUser.Role == UserRole.Customer ? currentUser.Person?.Id ?? 0 : null;

    /// <summary>
    /// The Customer <paramref name="customerId"/> as the caller may read their accounts (net-worth R1, R9;
    /// tax-year-events R1): a TenantAdmin any Customer of the Tenant, an Adviser an assigned one, a Customer themselves,
    /// a SystemAdmin a Customer of any Tenant. Any other id is not found.
    /// </summary>
    public static async Task<User> ReadableCustomerAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid customerId, CancellationToken cancellationToken)
    {
        if (currentUser.Role == UserRole.Customer && customerId != currentUser.PublicId)
        {
            throw new NotFoundException("Customer", customerId);
        }

        var assignedAdviserId = AssignedAdviserInternalId(currentUser);
        var customers = db.Users.AsNoTracking()
            .Where(user => user.PublicId == customerId && user.Role == UserRole.Customer);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            var tenantId = currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
            customers = customers.Where(user => user.TenantId == tenantId);
        }

        if (assignedAdviserId is not null)
        {
            customers = customers.Where(user => user.AdviserId == assignedAdviserId);
        }

        return await customers.SingleOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException("Customer", customerId);
    }

    /// <summary>
    /// The Accounts the caller may read (accounts R1, R17, R18): a TenantAdmin and a ComplianceOfficer every Account of the
    /// Tenant, an Adviser those of assigned Customers, a Customer their own, a SystemAdmin those of any Tenant. A fund
    /// account only for a caller who holds <c>managed-funds.read</c> (managed-funds R13).
    /// </summary>
    public static IQueryable<Account> Readable(IApplicationDbContext db, ICurrentUser currentUser) =>
        ReadableWithOwner(db, currentUser).Select(row => row.Account);

    /// <summary>The Accounts a write of the caller may name: as <see cref="Readable"/>, but a fund account needs
    /// <c>managed-funds.manage</c> beside the permission of the route (managed-funds R13).</summary>
    public static IQueryable<Account> Writable(IApplicationDbContext db, ICurrentUser currentUser) =>
        WritableWithOwner(db, currentUser).Select(row => row.Account);

    /// <summary><see cref="Readable"/>, each with its owner.</summary>
    public static IQueryable<OwnedAccount> ReadableWithOwner(IApplicationDbContext db, ICurrentUser currentUser) =>
        InScope(db, currentUser, currentUser.Holds(Policies.ManagedFundsRead));

    /// <summary><see cref="Writable"/>, each with its owner.</summary>
    public static IQueryable<OwnedAccount> WritableWithOwner(IApplicationDbContext db, ICurrentUser currentUser) =>
        InScope(db, currentUser, currentUser.Holds(Policies.ManagedFundsManage));

    private static IQueryable<OwnedAccount> InScope(IApplicationDbContext db, ICurrentUser currentUser, bool withFundAccounts)
    {
        var assignedAdviserId = AssignedAdviserInternalId(currentUser);
        var selfCustomerId = SelfCustomerId(currentUser);
        var query = OwnedAccount.Query(db)
            .Where(row => row.Account.ManagedFundId != null
                ? withFundAccounts
                : (assignedAdviserId == null || row.Customer!.AdviserId == assignedAdviserId)
                  && (selfCustomerId == null || row.Account.CustomerId == selfCustomerId));

        if (currentUser.Role != UserRole.SystemAdmin)
        {
            query = query.Where(row => row.Account.TenantId == currentUser.TenantId);
        }

        return query;
    }
}
