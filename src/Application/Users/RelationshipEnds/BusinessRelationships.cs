using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Users.RelationshipEnds;

/// <summary>Due-diligence-file-and-register R4, R7, R10: the reads of the ends of the business relationship that other
/// features call.</summary>
public static class BusinessRelationships
{
    /// <summary>R4: whether the Customer has an end in force.</summary>
    public static Task<bool> HasEndInForceAsync(IApplicationDbContext db, int customerId, CancellationToken cancellationToken) =>
        db.BusinessRelationshipEnds.AsNoTracking().IgnoreQueryFilters()
            .AnyAsync(end => end.CustomerId == customerId && end.WithdrawnAt == null, cancellationToken);

    /// <summary>R7: refuses with <c>business_relationship_ended</c> while the Customer has an end in force.</summary>
    public static async Task EnsureNotEndedAsync(IApplicationDbContext db, int customerId, CancellationToken cancellationToken)
    {
        if (await HasEndInForceAsync(db, customerId, cancellationToken))
        {
            throw new BusinessRelationshipEndedException();
        }
    }

    /// <summary>R10: the items of <paramref name="ends"/>, in their order, with the PublicIds of the people.</summary>
    public static async Task<List<RelationshipEndDto>> ItemsAsync(
        IApplicationDbContext db, IReadOnlyCollection<BusinessRelationshipEnd> ends, CancellationToken cancellationToken)
    {
        var ids = ends.Select(row => row.RecordedByUserId)
            .Concat(ends.Select(row => row.WithdrawnByUserId).OfType<int>())
            .Distinct()
            .ToList();
        var publicIds = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
        return ends
            .Select(row => new RelationshipEndDto(
                row.PublicId,
                row.EndedOn,
                row.Note,
                new RelationshipEndPersonDto(publicIds[row.RecordedByUserId], row.RecordedByName),
                row.RecordedAt,
                row.WithdrawnByUserId is { } withdrawnBy
                    ? new RelationshipEndWithdrawalDto(
                        new RelationshipEndPersonDto(publicIds[withdrawnBy], row.WithdrawnByName!), row.WithdrawnAt!.Value, row.WithdrawalNote!)
                    : null))
            .ToList();
    }
}
