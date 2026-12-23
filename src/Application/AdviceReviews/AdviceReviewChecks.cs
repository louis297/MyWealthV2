using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>
/// Advice-review R5 to R7, R11 to R15, R22: the advice review check of one Customer. It works out each kind the Customer has a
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
        var assessment = await AdviceReviewReader.AssessmentAsync(db, tenantId, customerId, cancellationToken);

        List<AdviceReviewReason> found =
        [
            .. Scheduled(tenantId, customerId, records, today, now),
            .. await FactFindAsync(tenantId, customerId, records, settings, now, cancellationToken),
            .. RiskProfile(tenantId, customerId, records, assessment, settings, today, now),
            .. await WithdrawnAsync(tenantId, customerId, records, now, cancellationToken)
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

    /// <summary>R12: the working version of the fact find is a later one than a record rests on, or the record rests on none and
    /// the Customer has a fact find now.</summary>
    private async Task<IEnumerable<AdviceReviewReason>> FactFindAsync(
        int tenantId,
        int customerId,
        IReadOnlyList<LookedAtRecord> records,
        AdviceReviewSettings settings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (records.Count == 0 || !settings.Names(AdviceReviewReasonKind.FactFindChanged))
        {
            return [];
        }

        var versions = await db.FactFinds.AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.CustomerId == customerId)
            .SelectMany(row => row.Versions)
            .ToDictionaryAsync(version => version.Id, version => version.Number, cancellationToken);
        if (versions.Count == 0)
        {
            return [];
        }

        var working = versions.Values.Max();
        return records
            .Select(record => (Record: record, From: record.FactFindVersionId is { } kept ? versions[kept] : (int?)null))
            .Where(entry => entry.From is null || entry.From < working)
            .Select(entry => AdviceReviewReason.RaiseFactFindChanged(
                tenantId, customerId, entry.Record.Id, working,
                AdviceSnapshots.Write(new FactFindChangedDetail(entry.From, working)), now));
    }

    /// <summary>R13: the risk profile is another one than a record rests on. R14: the answers are older than the firm
    /// allows.</summary>
    private static IEnumerable<AdviceReviewReason> RiskProfile(
        int tenantId,
        int customerId,
        IReadOnlyList<LookedAtRecord> records,
        CurrentAssessment? assessment,
        AdviceReviewSettings settings,
        DateOnly today,
        DateTimeOffset now)
    {
        if (settings.Names(AdviceReviewReasonKind.RiskProfileChanged))
        {
            foreach (var record in records.Where(record =>
                         !string.Equals(record.ProfileName, assessment?.Profile, StringComparison.OrdinalIgnoreCase)))
            {
                yield return AdviceReviewReason.RaiseRiskProfileChanged(
                    tenantId, customerId, record.Id, assessment?.Id,
                    AdviceSnapshots.Write(new RiskProfileChangedDetail(record.ProfileName, assessment?.Profile, assessment?.PublicId)),
                    now);
            }
        }

        if (records.Count > 0
            && assessment is not null
            && AdviceReviewSchedule.NextOn(assessment.StatedOn, settings.RiskProfileMonths) is { } dueOn
            && AdviceReviewSchedule.IsDue(dueOn, today))
        {
            yield return AdviceReviewReason.RaiseRiskProfileAge(
                tenantId, customerId, assessment.Id,
                AdviceSnapshots.Write(new RiskProfileAgeDetail(assessment.PublicId, assessment.StatedOn, dueOn)), now);
        }
    }

    /// <summary>R15: the assessment a record rests on was withdrawn. No setting turns it off.</summary>
    private async Task<IEnumerable<AdviceReviewReason>> WithdrawnAsync(
        int tenantId, int customerId, IReadOnlyList<LookedAtRecord> records, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ids = records.Select(record => record.AssessmentId).OfType<int>().Distinct().ToList();
        var withdrawn = await db.RiskProfileAssessments.AsNoTracking()
            .Where(row => ids.Contains(row.Id) && row.WithdrawnAt != null)
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        return records
            .Where(record => record.AssessmentId is { } id && withdrawn.ContainsKey(id))
            .Select(record => AdviceReviewReason.RaiseAssessmentWithdrawn(
                tenantId, customerId, record.Id, record.AssessmentId!.Value,
                AdviceSnapshots.Write(new AssessmentWithdrawnDetail(withdrawn[record.AssessmentId.Value])), now));
    }
}
