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

    /// <summary>The Tenant <paramref name="tenantId"/> with its risk ratings, whatever the caller's Tenant.</summary>
    public static Task<Tenant> TenantAsync(IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.RiskRatingRows)
            .SingleAsync(row => row.Id == tenantId, cancellationToken);

    /// <summary>R10, R29: when the record was last reviewed and the day of its next review, by the settings of now.
    /// A rating that left the list gives no interval (R15).</summary>
    public static async Task<ReviewDates> DatesAsync(
        IApplicationDbContext db, int tenantId, int recordId, DueDiligenceSubmission approved, CancellationToken cancellationToken) =>
        Dates(
            await TenantAsync(db, tenantId, cancellationToken),
            approved,
            await LatestNoUpdateAtAsync(db, recordId, cancellationToken));

    /// <summary>R29: the time of the latest no-update decision of the record, or null.</summary>
    public static Task<DateTimeOffset?> LatestNoUpdateAtAsync(IApplicationDbContext db, int recordId, CancellationToken cancellationToken) =>
        db.NoUpdateDecisions.IgnoreQueryFilters().AsNoTracking()
            .Where(decision => decision.RecordId == recordId)
            .MaxAsync(decision => (DateTimeOffset?)decision.DecidedAt, cancellationToken);

    /// <summary><see cref="DatesAsync"/> for a Tenant and a latest decision already loaded.</summary>
    public static ReviewDates Dates(Tenant tenant, DueDiligenceSubmission approved, DateTimeOffset? latestNoUpdateAt)
    {
        var lastReviewedAt = DueDiligenceRecord.LastReviewedAt(approved.DecidedAt!.Value, latestNoUpdateAt);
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

    /// <summary>R38: the kinds a caller who reads screening, ratings and alerts as said may read.</summary>
    public static IReadOnlyList<ReviewReasonKind> Readable(bool readsScreening, bool readsRating, bool readsAlerts) =>
        ReviewReasonAccess.Readable(policy =>
            (policy == Common.Security.Policies.DueDiligenceScreen && readsScreening)
            || (policy == Common.Security.Policies.DueDiligenceApprove && readsRating)
            || (policy == Common.Security.Policies.MonitoringAlertsManage && readsAlerts));

    /// <summary>Account-monitoring R23: whether <paramref name="currentUser"/> reads alerts and the reasons they raise.</summary>
    public static bool ReadsAlerts(ICurrentUser currentUser) =>
        currentUser.Role is { } role && Common.Security.RolePermissions.Has(role, Common.Security.Policies.MonitoringAlertsManage);

    /// <summary>R34: <c>review</c> on the staff read, or null for a record that is not approved.</summary>
    public static async Task<DueDiligenceReviewStateDto?> StateAsync(
        IApplicationDbContext db,
        DueDiligenceRecord? record,
        bool readsScreening,
        bool readsRating,
        bool readsAlerts,
        CancellationToken cancellationToken)
    {
        if (record?.Status != DueDiligenceSubmissionStatus.Approved || record.ApprovedSubmission is not { } approved)
        {
            return null;
        }

        var open = await OpenAsync(db, record.Id, cancellationToken);
        var kinds = Readable(readsScreening, readsRating, readsAlerts);
        var reasons = open.Select(reason => reason.Kind).Where(kinds.Contains).Distinct().Order()
            .Select(kind => kind.ToString()).ToList();
        var dates = await DatesAsync(db, record.TenantId, record.Id, approved, cancellationToken);
        var dueSince = open.Count == 0 ? (DateTimeOffset?)null : open.Min(reason => reason.RaisedAt);
        return readsRating
            ? new DueDiligenceReviewStateWithNextDto(open.Count > 0, dueSince, dates.LastReviewedAt, reasons, dates.NextReviewOn)
            : new DueDiligenceReviewStateDto(open.Count > 0, dueSince, dates.LastReviewedAt, reasons);
    }

    /// <summary>R7: the open reasons of the record, oldest first.</summary>
    public static Task<List<DueDiligenceReviewReason>> OpenAsync(IApplicationDbContext db, int recordId, CancellationToken cancellationToken) =>
        db.DueDiligenceReviewReasons.AsNoTracking()
            .Where(reason => reason.RecordId == recordId && reason.Status == ReviewReasonStatus.Open)
            .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
            .ToListAsync(cancellationToken);
}
