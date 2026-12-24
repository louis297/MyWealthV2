using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R6: a given record that is looked at, with what it rests on and its review days (R11, R33).</summary>
internal sealed record LookedAtRecord(
    int Id,
    Guid PublicId,
    string Title,
    DateOnly GivenOn,
    DateTimeOffset GivenAt,
    int? FactFindVersionId,
    int? AssessmentId,
    string? ProfileName,
    DateOnly LastReviewedOn,
    DateOnly? NextReviewOn);

/// <summary>Advice-review R31, R33: when the last no-new-advice decision of a Customer was taken, and what the person had in front
/// of them: the version of the fact find and the name of the risk profile, each null for none.</summary>
internal sealed record LatestDecision(DateTimeOffset At, int? FactFindVersionId, string? ProfileName)
{
    /// <summary>R12, R13: whether the person looked at <paramref name="record"/>, which was given before.</summary>
    public bool LookedAt(LookedAtRecord record) => At > record.GivenAt;
}

/// <summary>Risk-profiles R27: the current assessment of a Customer.</summary>
internal sealed record CurrentAssessment(int Id, Guid PublicId, string Profile, DateOnly StatedOn);

/// <summary>Advice-review: what the check and the reads share, for one Customer.</summary>
internal static class AdviceReviewReader
{
    /// <summary>R6: the given records of the Customer that no later given record replaces and whose latest decision is not
    /// <c>Declined</c>. A declined one that replaces an earlier record is looked at: with neither of the two, nobody would look at
    /// the advice of the Customer again.</summary>
    public static IQueryable<AdviceRecord> LookedAt(IApplicationDbContext db, int tenantId, int customerId) =>
        db.AdviceRecords.AsNoTracking().Where(record =>
            record.TenantId == tenantId
            && record.CustomerId == customerId
            && record.Status == AdviceRecordStatus.Given
            && !db.AdviceRecords.Any(later =>
                later.ReplacesAdviceRecordId == record.Id && later.Status == AdviceRecordStatus.Given)
            && (record.ReplacesAdviceRecordId != null
                || record.Decisions.OrderByDescending(line => line.RecordedAt).ThenByDescending(line => line.Id)
                    .Select(line => (AdviceOutcome?)line.Outcome).FirstOrDefault() != AdviceOutcome.Declined));

    /// <summary>R11, R33, R37: those records with their days by <paramref name="settings"/>, the one given last first.</summary>
    public static async Task<IReadOnlyList<LookedAtRecord>> RecordsAsync(
        IApplicationDbContext db,
        int tenantId,
        int customerId,
        AdviceReviewSettings settings,
        LatestDecision? latestDecision,
        CancellationToken cancellationToken)
    {
        var decidedOn = latestDecision is { At: var at } ? DateOnly.FromDateTime(at.UtcDateTime) : (DateOnly?)null;
        var rows = await LookedAt(db, tenantId, customerId)
            .OrderByDescending(record => record.GivenOn)
            .ThenByDescending(record => record.GivenAt)
            .ThenByDescending(record => record.Id)
            .Select(record => new
            {
                record.Id,
                record.PublicId,
                record.Title,
                GivenOn = record.GivenOn!.Value,
                GivenAt = record.GivenAt!.Value,
                record.FactFindVersionId,
                record.AssessmentId,
                record.ProfileName
            })
            .ToListAsync(cancellationToken);
        return rows
            .Select(row =>
            {
                var lastReviewedOn = AdviceReviewSchedule.LastReviewedOn(row.GivenOn, decidedOn);
                return new LookedAtRecord(
                    row.Id, row.PublicId, row.Title, row.GivenOn, row.GivenAt, row.FactFindVersionId, row.AssessmentId,
                    row.ProfileName, lastReviewedOn, AdviceReviewSchedule.NextOn(lastReviewedOn, settings.ReviewMonths));
            })
            .ToList();
    }

    /// <summary>The advice review settings of the Tenant as they are now.</summary>
    public static async Task<AdviceReviewSettings> SettingsAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        (await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken)).AdviceReview;

    /// <summary>R31, R33: the last no-new-advice decision of the Customer, or null. The name of the profile stays when the
    /// assessment was withdrawn since.</summary>
    public static Task<LatestDecision?> LatestDecisionAsync(
        IApplicationDbContext db, int tenantId, int customerId, CancellationToken cancellationToken) =>
        db.AdviceReviewDecisions.AsNoTracking()
            .Where(decision => decision.TenantId == tenantId && decision.CustomerId == customerId)
            .OrderByDescending(decision => decision.DecidedAt).ThenByDescending(decision => decision.Id)
            .Select(decision => new LatestDecision(
                decision.DecidedAt,
                decision.FactFindVersionId,
                db.RiskProfileAssessments.Where(row => row.Id == decision.AssessmentId)
                    .Select(row => row.Profile.Name).FirstOrDefault()))
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Risk-profiles R27: the assessment in force with the latest stated day, then the last recorded; or null.</summary>
    public static Task<CurrentAssessment?> AssessmentAsync(
        IApplicationDbContext db, int tenantId, int customerId, CancellationToken cancellationToken) =>
        db.RiskProfileAssessments.AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.CustomerId == customerId && row.WithdrawnAt == null)
            .OrderByDescending(row => row.StatedOn).ThenByDescending(row => row.RecordedAt).ThenByDescending(row => row.Id)
            .Select(row => new CurrentAssessment(row.Id, row.PublicId, row.Profile.Name, row.StatedOn))
            .FirstOrDefaultAsync(cancellationToken);
}
