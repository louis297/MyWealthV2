using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-entities R37, R39: the kind of holder of a Customer's due diligence record, for the features
/// that read the kind alone: the tax profile, the interest posting and the FIF report.</summary>
public static class HolderKinds
{
    /// <summary>The kind of holder of the record of <paramref name="customerId"/>, or null when the Customer has
    /// none.</summary>
    public static Task<HolderKind?> OfAsync(IApplicationDbContext db, int customerId, CancellationToken cancellationToken) =>
        db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(record => record.CustomerId == customerId)
            .Select(record => (HolderKind?)record.HolderKind)
            .SingleOrDefaultAsync(cancellationToken);
}
