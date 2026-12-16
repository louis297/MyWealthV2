using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Users;

internal static class CustomerScope
{
    /// <summary>Compliance-role R11: the whole Tenant for a holder of <c>customers.manage</c> or of
    /// <c>due-diligence.manage</c>; the assigned Customers for every other caller.</summary>
    public static bool ManagesTenant(ICurrentUser currentUser) =>
        currentUser.Holds(Policies.CustomersManage) || currentUser.Holds(Policies.DueDiligenceManage);

    public static int? AssignedAdviserInternalId(ICurrentUser currentUser) =>
        ManagesTenant(currentUser) ? null : currentUser.Person?.Id;

    /// <summary>The Customer for a TenantAdmin (the tenant) or the assigned Adviser; else 404. Every route under
    /// <c>/users/customers/{customerId}</c> loads its Customer here.</summary>
    public static async Task<User> CustomerAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var assignedAdviserId = AssignedAdviserInternalId(currentUser);
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(
                   row => row.PublicId == customerId
                          && row.Role == UserRole.Customer
                          && row.TenantId == currentUser.TenantId
                          && (assignedAdviserId == null || row.AdviserId == assignedAdviserId),
                   cancellationToken)
               ?? throw new NotFoundException("Customer", customerId);
    }
}
