using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Users;

/// <summary>
/// Due-diligence-decision R32, R33, R36: whether a Customer is restricted, read at the moment a flow asks, and the
/// refusal of a flow that a restriction stops. The refusal names the action and never the reason (R37).
/// </summary>
public static class CustomerRestrictions
{
    /// <summary>R32: the Customer has a restriction in force. The Customer is one the flow has already found, so the
    /// read ignores the tenant filter, as the jobs that run for every tenant do.</summary>
    public static Task<bool> IsRestrictedAsync(IApplicationDbContext db, int customerId, CancellationToken cancellationToken) =>
        db.CustomerRestrictions.AsNoTracking().IgnoreQueryFilters()
            .AnyAsync(restriction => restriction.CustomerId == customerId && restriction.LiftedAt == null, cancellationToken);

    /// <summary>The customers of <paramref name="customerIds"/> that are restricted; they are customers the caller has
    /// already found.</summary>
    public static async Task<HashSet<int>> RestrictedAmongAsync(
        IApplicationDbContext db,
        IReadOnlyCollection<int> customerIds,
        CancellationToken cancellationToken) =>
        (await db.CustomerRestrictions.AsNoTracking().IgnoreQueryFilters()
            .Where(restriction => customerIds.Contains(restriction.CustomerId) && restriction.LiftedAt == null)
            .Select(restriction => restriction.CustomerId)
            .ToListAsync(cancellationToken))
        .ToHashSet();

    /// <summary>R33, R37: 400 <c>customer_restricted</c> when the Customer is restricted. <paramref name="action"/>
    /// completes "Cannot … while the customer is restricted", for example "place a buy order".</summary>
    public static async Task EnsureNotRestrictedAsync(
        IApplicationDbContext db,
        int customerId,
        string action,
        CancellationToken cancellationToken)
    {
        if (await IsRestrictedAsync(db, customerId, cancellationToken))
        {
            throw new CustomerRestrictedException(action);
        }
    }
}
