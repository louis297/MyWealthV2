using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>
/// Advice-review R5 to R7, R11, R22: the advice review check of one Customer. It works out each kind the Customer has a
/// fact for, writes each reason that is new by its fact key, and the time of the check, in one transaction. It reads local
/// tables only, closes nothing, and changes no record, fact find, assessment, portfolio or assignment. The worker and a person
/// both run it.
/// </summary>
public class AdviceReviewChecks(IApplicationDbContext db)
{
    /// <summary>Checks the Customer <paramref name="customerId"/> at <paramref name="now"/>, and returns the reasons it
    /// wrote.</summary>
    public virtual async Task<IReadOnlyList<AdviceReviewReason>> CheckAsync(
        int customerId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        try
        {
            return await TryCheckAsync(customerId, now, cancellationToken);
        }
        catch (Common.Exceptions.ValidationException exception) when (IsUniqueConstraint(exception))
        {
            // R7: another check wrote the same fact first; the reason is that check's. Read the keys again.
            db.ClearTrackedChanges();
            return await TryCheckAsync(customerId, now, cancellationToken);
        }
    }

    private static bool IsUniqueConstraint(Common.Exceptions.ValidationException exception) =>
        exception.Errors.Values.Any(messages => messages.Contains("A unique constraint was violated."));

    private async Task<IReadOnlyList<AdviceReviewReason>> TryCheckAsync(
        int customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var tenantId = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.Id == customerId)
            .Select(user => user.TenantId!.Value)
            .SingleAsync(cancellationToken);
        var settings = await AdviceReviewReader.SettingsAsync(db, tenantId, cancellationToken);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var records = await AdviceReviewReader.RecordsAsync(
            db, tenantId, customerId, settings, latestDecisionAt: null, cancellationToken);

        List<AdviceReviewReason> found =
        [
            .. Scheduled(tenantId, customerId, records, today, now)
        ];

        // R7: once per fact, open or closed, for good.
        var keys = (await db.AdviceReviewReasons.AsNoTracking()
                .Where(reason => reason.CustomerId == customerId && reason.FactKey != null)
                .Select(reason => new { reason.Kind, reason.FactKey })
                .ToListAsync(cancellationToken))
            .Select(reason => (reason.Kind, reason.FactKey!))
            .ToHashSet();
        var written = found.Where(reason => keys.Add((reason.Kind, reason.FactKey!))).ToList();
        foreach (var reason in written)
        {
            reason.CreatedBy = Common.Security.SystemActor.Name;
            db.AdviceReviewReasons.Add(reason);
        }

        // R22, R25: the time of the check, also when it found nothing.
        var check = await db.AdviceReviewChecks.SingleOrDefaultAsync(row => row.CustomerId == customerId, cancellationToken);
        if (check is null)
        {
            db.AdviceReviewChecks.Add(AdviceReviewCheck.Start(tenantId, customerId, now));
        }
        else
        {
            check.Checked(now);
        }

        await db.ExecuteInTransactionAsync(token => db.SaveChangesAsync(token), cancellationToken);
        return written;
    }

    /// <summary>R11: the day the firm set for the next review of a record has come.</summary>
    private static IEnumerable<AdviceReviewReason> Scheduled(
        int tenantId, int customerId, IEnumerable<LookedAtRecord> records, DateOnly today, DateTimeOffset now) =>
        records.Where(record => AdviceReviewSchedule.IsDue(record.NextReviewOn, today))
            .Select(record => AdviceReviewReason.RaiseScheduledReview(
                tenantId, customerId, record.Id, record.NextReviewOn!.Value,
                AdviceSnapshots.Write(new ScheduledReviewDetail(record.NextReviewOn.Value)), now));
}
