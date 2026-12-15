using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R3, R5: the approved submission of a record, which every write of the review and every
/// reason is raised against.</summary>
internal sealed record ApprovedRecord(int TenantId, int RecordId, int SubmissionId, int Number);

/// <summary>Due-diligence-review R10, R29: when a record was last reviewed, and the day of its next review or none.</summary>
internal sealed record ReviewDates(DateTimeOffset LastReviewedAt, DateOnly? NextReviewOn);

/// <summary>Due-diligence-review: what the reads, the writes and the check share.</summary>
internal static class ReviewReader
{
    /// <summary>R3: the record of <paramref name="customerId"/> with its approved submission, or null when the Customer
    /// has no record or it is not <c>Approved</c>.</summary>
    public static async Task<ApprovedRecord?> ApprovedAsync(
        IApplicationDbContext db, int customerId, CancellationToken cancellationToken)
    {
        var record = await db.DueDiligenceRecords.AsNoTracking()
            .Where(row => row.CustomerId == customerId && row.Status == DueDiligenceSubmissionStatus.Approved)
            .Select(row => new
            {
                row.TenantId,
                row.Id,
                Approved = row.Submissions
                    .Where(submission => submission.Status == DueDiligenceSubmissionStatus.Approved)
                    .OrderByDescending(submission => submission.Number)
                    .Select(submission => new { submission.Id, submission.Number })
                    .First()
            })
            .SingleOrDefaultAsync(cancellationToken);
        return record is null ? null : new ApprovedRecord(record.TenantId, record.Id, record.Approved.Id, record.Approved.Number);
    }

    /// <summary>The id of the record of <paramref name="customerId"/>, or null.</summary>
    public static Task<int?> RecordIdAsync(IApplicationDbContext db, int customerId, CancellationToken cancellationToken) =>
        db.DueDiligenceRecords.AsNoTracking()
            .Where(record => record.CustomerId == customerId)
            .Select(record => (int?)record.Id)
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>R10, R29: when the record was last reviewed and the day of its next review, by the settings of now.
    /// A rating that left the list gives no interval (R15).</summary>
    public static async Task<ReviewDates> DatesAsync(
        IApplicationDbContext db, int tenantId, int recordId, DueDiligenceSubmission approved, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.RiskRatingRows)
            .SingleAsync(row => row.Id == tenantId, cancellationToken);
        var lastReviewedAt = approved.DecidedAt!.Value;
        var rating = tenant.RiskRatingNamed(approved.RiskRatingName);
        var next = rating is null
            ? null
            : ReviewSchedule.NextReviewOn(
                DateOnly.FromDateTime(lastReviewedAt.UtcDateTime),
                rating.ReviewMonths,
                tenant.Review.EnhancedReviewMonths,
                approved.Level == DueDiligenceLevel.Enhanced);
        return new ReviewDates(lastReviewedAt, next);
    }
}
