using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R26 to R28: the reasons another write closes. Each method changes the open reasons and leaves the save
/// to that write, so that both are in its transaction, and returns how many it closed.</summary>
internal static class AdviceReviewClosings
{
    /// <summary>R26: the give of <paramref name="record"/> closes the reasons about the record it replaces and those about the
    /// Customer. <see cref="AdviceReviewReasonKind.AdviceNotInForce"/> is about an assignment and only names a record (R19).</summary>
    public static async Task<int> NewAdviceAsync(
        IApplicationDbContext db, AdviceRecord record, AdviceReviewCloser by, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var replaced = record.ReplacesAdviceRecordId;
        var reasons = await Open(db, record.TenantId)
            .Where(reason => reason.CustomerId == record.CustomerId
                && ((reason.AdviceRecordId == null && reason.AssignmentId == null)
                    || (replaced != null
                        && reason.AdviceRecordId == replaced
                        && reason.Kind != AdviceReviewReasonKind.AdviceNotInForce)))
            .ToListAsync(cancellationToken);
        reasons.ForEach(reason => reason.CloseByNewAdvice(record.Id, by, at));
        return reasons.Count;
    }

    private static IQueryable<AdviceReviewReason> Open(IApplicationDbContext db, int tenantId) =>
        db.AdviceReviewReasons.Where(reason =>
            reason.TenantId == tenantId && reason.Status == AdviceReviewReasonStatus.Open);
}
