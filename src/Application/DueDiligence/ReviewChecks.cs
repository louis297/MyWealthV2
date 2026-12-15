using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-review R5, R6, R10 to R15, R19: the review check of one approved record. It works out each kind the
/// record has a fact for, writes each reason that is new by its fact key, and the time of the check, in one transaction.
/// It reads local tables only, closes nothing, and does not change the record. The worker and a person both run it.
/// </summary>
public class ReviewChecks(IApplicationDbContext db)
{
    /// <summary>Checks the record <paramref name="recordId"/> at <paramref name="now"/>, and returns the reasons it
    /// wrote. A record that is not approved gets nothing.</summary>
    public async Task<IReadOnlyList<DueDiligenceReviewReason>> CheckAsync(
        int recordId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        try
        {
            return await TryCheckAsync(recordId, now, cancellationToken);
        }
        catch (Common.Exceptions.ValidationException exception) when (IsUniqueConstraint(exception))
        {
            // R6: another check wrote the same fact first; the reason is that check's. Read the keys again.
            db.ClearTrackedChanges();
            return await TryCheckAsync(recordId, now, cancellationToken);
        }
    }

    private static bool IsUniqueConstraint(Common.Exceptions.ValidationException exception) =>
        exception.Errors.Values.Any(messages => messages.Contains("A unique constraint was violated."));

    private async Task<IReadOnlyList<DueDiligenceReviewReason>> TryCheckAsync(
        int recordId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var record = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Submissions)
            .SingleAsync(row => row.Id == recordId, cancellationToken);
        if (record.Status != DueDiligenceSubmissionStatus.Approved || record.ApprovedSubmission is not { } approved)
        {
            return [];
        }

        var keys = (await db.DueDiligenceReviewReasons.IgnoreQueryFilters().AsNoTracking()
                .Where(reason => reason.RecordId == recordId && reason.FactKey != null)
                .Select(reason => new { reason.Kind, reason.FactKey })
                .ToListAsync(cancellationToken))
            .Select(reason => (reason.Kind, reason.FactKey!))
            .ToHashSet();
        var written = new List<DueDiligenceReviewReason>();
        void Raise(DueDiligenceReviewReason reason)
        {
            // R6: once per fact, open or closed, for the life of the record.
            if (keys.Add((reason.Kind, reason.FactKey!)))
            {
                written.Add(reason);
            }
        }

        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // R10: the day the firm set has come.
        var dates = await ReviewReader.DatesAsync(db, record.TenantId, recordId, approved, cancellationToken);
        if (ReviewSchedule.IsDue(dates.NextReviewOn, today))
        {
            Raise(DueDiligenceReviewReason.RaiseScheduledReview(record.TenantId, recordId, approved.Id, dates.NextReviewOn!.Value, now));
        }

        foreach (var reason in written)
        {
            reason.CreatedBy = Common.Security.SystemActor.Name;
            db.DueDiligenceReviewReasons.Add(reason);
        }

        // R19, R22: the time of the check, also when it found nothing.
        var check = await db.DueDiligenceReviewChecks.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.RecordId == recordId, cancellationToken);
        if (check is null)
        {
            db.DueDiligenceReviewChecks.Add(DueDiligenceReviewCheck.Start(record.TenantId, recordId, now));
        }
        else
        {
            check.Checked(now);
        }

        await db.ExecuteInTransactionAsync(token => db.SaveChangesAsync(token), cancellationToken);
        return written;
    }
}
