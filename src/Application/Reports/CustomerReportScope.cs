using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Reports;

public static class CustomerReportScope
{
    public static void Ensure(User customer, UserRole role, ICurrentUser currentUser)
    {
        if (role == UserRole.Customer && currentUser.PublicId != customer.PublicId)
        {
            throw new NotFoundException("Customer", customer.PublicId);
        }

        if (role == UserRole.Adviser && customer.AdviserId != currentUser.Person?.Id)
        {
            throw new NotFoundException("Customer", customer.PublicId);
        }
    }

    /// <summary>The Customer of the caller's Tenant, inside the caller's scope; otherwise 404.</summary>
    public static async Task<User> EnsureCustomerAsync(
        IApplicationDbContext db,
        ReportCaller caller,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var customer = await db.Users.AsNoTracking()
                           .SingleOrDefaultAsync(
                               row => row.PublicId == customerId
                                      && row.TenantId == caller.TenantId
                                      && row.Role == UserRole.Customer,
                               cancellationToken)
                       ?? throw new NotFoundException("Customer", customerId);

        Ensure(customer, caller.Role, caller.User);
        return customer;
    }

    /// <summary>
    /// Whether the caller sees a stored schedule of a Customer report in the schedule list: a Customer their own, an
    /// Adviser those of an assigned Customer. <paramref name="customerAdvisers"/> maps a Customer's PublicId to the
    /// assigned Adviser's Person id.
    /// </summary>
    public static bool IsScheduleVisible(
        Guid customerId,
        ReportCaller caller,
        IReadOnlyDictionary<Guid, int?> customerAdvisers)
    {
        if (caller.Role == UserRole.Customer && caller.User.PublicId != customerId)
        {
            return false;
        }

        return caller.Role != UserRole.Adviser
               || (customerAdvisers.TryGetValue(customerId, out var adviserPersonId)
                   && adviserPersonId == caller.User.Person?.Id);
    }
}
