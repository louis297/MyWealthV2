using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>
/// Advice-review R5 to R7, R11 to R19, R22: the advice review check of one Customer. It works out each kind the Customer has a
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
        var decision = await AdviceReviewReader.LatestDecisionAsync(db, tenantId, customerId, cancellationToken);
        var records = await AdviceReviewReader.RecordsAsync(db, tenantId, customerId, settings, decision, cancellationToken);
        var assessment = await AdviceReviewReader.AssessmentAsync(db, tenantId, customerId, cancellationToken);

        List<AdviceReviewReason> found =
        [
            .. Scheduled(tenantId, customerId, records, today, now),
            .. await FactFindAsync(tenantId, customerId, records, decision, settings, now, cancellationToken),
            .. RiskProfile(tenantId, customerId, records, decision, assessment, settings, today, now),
            .. await WithdrawnAsync(tenantId, customerId, records, now, cancellationToken),
            .. await AssignmentsAsync(tenantId, customerId, settings, now, cancellationToken)
        ];

        var earlier = await db.AdviceReviewReasons.AsNoTracking()
            .Where(reason => reason.CustomerId == customerId && reason.FactKey != null)
            .Select(reason => new
            {
                reason.Id,
                reason.Kind,
                reason.FactKey,
                reason.AdviceRecordId,
                reason.Status,
                ClosedByWithdrawnAdvice = db.AdviceRecords.Any(record =>
                    record.Id == reason.ClosedByAdviceRecordId && record.Status == AdviceRecordStatus.Withdrawn)
            })
            .ToListAsync(cancellationToken);

        // R11: one review of a record at a time, also when the months of the firm give another day now.
        var underReview = earlier
            .Where(reason => reason.Kind == AdviceReviewReasonKind.ScheduledReview && reason.Status == AdviceReviewReasonStatus.Open)
            .Select(reason => reason.AdviceRecordId)
            .ToHashSet();

        // R7: once per fact, open or closed. Two closed reasons do not count: one whose closing advice was withdrawn, and an
        // AdviceNotInForce, which nothing closes while it holds. What is found after such a one has a key that names it.
        var keys = earlier.ToDictionary(
            reason => (reason.Kind, reason.FactKey!),
            reason => reason.Status == AdviceReviewReasonStatus.Closed
                      && (reason.ClosedByWithdrawnAdvice || reason.Kind == AdviceReviewReasonKind.AdviceNotInForce)
                ? reason.Id
                : (int?)null);
        var written = found
            .Where(reason => reason.Kind != AdviceReviewReasonKind.ScheduledReview || !underReview.Contains(reason.AdviceRecordId))
            .Where(reason =>
            {
                while (keys.TryGetValue((reason.Kind, reason.FactKey!), out var noLongerCounts))
                {
                    if (noLongerCounts is not { } id)
                    {
                        return false;
                    }

                    reason.Follow(id);
                }

                return true;
            })
            .ToList();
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
    /// the Customer has a fact find now; and nobody decided on that version since the give.</summary>
    private async Task<IEnumerable<AdviceReviewReason>> FactFindAsync(
        int tenantId,
        int customerId,
        IReadOnlyList<LookedAtRecord> records,
        LatestDecision? decision,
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
        var workingIsDecidedOn = decision?.FactFindVersionId is { } seen && versions[seen] == working;
        return records
            .Where(record => !(workingIsDecidedOn && decision!.LookedAt(record)))
            .Select(record => (Record: record, From: record.FactFindVersionId is { } kept ? versions[kept] : (int?)null))
            .Where(entry => entry.From is null || entry.From < working)
            .Select(entry => AdviceReviewReason.RaiseFactFindChanged(
                tenantId, customerId, entry.Record.Id, working,
                AdviceSnapshots.Write(new FactFindChangedDetail(entry.From, working)), now));
    }

    /// <summary>R13: the risk profile is another one than a record rests on, and than the one a person decided on since the give.
    /// R14: the answers are older than the firm allows.</summary>
    private static IEnumerable<AdviceReviewReason> RiskProfile(
        int tenantId,
        int customerId,
        IReadOnlyList<LookedAtRecord> records,
        LatestDecision? decision,
        CurrentAssessment? assessment,
        AdviceReviewSettings settings,
        DateOnly today,
        DateTimeOffset now)
    {
        if (settings.Names(AdviceReviewReasonKind.RiskProfileChanged))
        {
            foreach (var record in records.Where(record =>
                         !IsProfileOfToday(record.ProfileName)
                         && !(decision is not null && decision.LookedAt(record) && IsProfileOfToday(decision.ProfileName))))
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

        bool IsProfileOfToday(string? name) => string.Equals(name, assessment?.Profile, StringComparison.OrdinalIgnoreCase);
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

    /// <summary>R16 to R19: the Active assignments of the Custodial accounts of the Customer, by the status of the advice link of
    /// each (advice-assignments R10).</summary>
    private async Task<IReadOnlyList<AdviceReviewReason>> AssignmentsAsync(
        int tenantId, int customerId, AdviceReviewSettings settings, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var assignments = await db.AccountPortfolioAssignments.AsNoTracking()
            .Include(assignment => assignment.AdviceLines)
            .Where(assignment => assignment.TenantId == tenantId
                                 && assignment.Status == AssignmentStatus.Active
                                 && db.Accounts.Any(account => account.Id == assignment.AccountId
                                                               && account.CustomerId == customerId
                                                               && account.CustodyMode == CustodyMode.Custodial))
            .OrderBy(assignment => assignment.Id)
            .ToListAsync(cancellationToken);
        if (assignments.Count == 0)
        {
            return [];
        }

        var links = assignments.ToDictionary(row => row.Id, row => row.AdviceLinesLatestFirst().FirstOrDefault());
        var linked = await AdviceLinkReader.OfAsync(db, links.Values.OfType<AssignmentAdviceLink>(), cancellationToken);
        var kept = await db.AdviceRecords.AsNoTracking()
            .SelectMany(record => record.Recommendations)
            .Where(row => linked.Keys.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.AdviceRecordId, row.PortfolioJson })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var portfolios = await PortfoliosAsync(assignments, cancellationToken);

        var found = new List<AdviceReviewReason>();
        foreach (var assignment in assignments)
        {
            var today = portfolios[assignment.PortfolioId];
            if (links[assignment.Id] is not { } link)
            {
                // R18: a line that is a note alone says why the account follows no advice, and raises nothing.
                if (settings.Names(AdviceReviewReasonKind.AssignedWithoutAdvice))
                {
                    found.Add(AdviceReviewReason.RaiseAssignedWithoutAdvice(
                        tenantId, customerId, assignment.Id, AdviceSnapshots.Write(new PortfolioDetail(today.Portfolio)), now));
                }

                continue;
            }

            var named = AdviceLinkReader.RecommendationOf(link, linked);
            switch (assignment.AdviceStatus(named?.State))
            {
                case AdviceLinkStatus.NotInForce:
                    found.Add(AdviceReviewReason.RaiseAdviceNotInForce(
                        tenantId, customerId, kept[named!.Id].AdviceRecordId, assignment.Id,
                        AdviceSnapshots.Write(new PortfolioDetail(today.Portfolio)), now));
                    break;
                case AdviceLinkStatus.Follows when kept[named!.Id] is { PortfolioJson: { } json } recommendation:
                    var before = AdviceSnapshots.Read<AdvicePortfolioDto>(json);
                    var names = before.SuitedProfiles.Select(profile => profile.Name).ToList();
                    if (settings.Names(AdviceReviewReasonKind.SuitedProfilesChanged)
                        && PortfolioComparison.NamesDiffer(names, today.SuitedProfiles))
                    {
                        found.Add(AdviceReviewReason.RaiseSuitedProfilesChanged(
                            tenantId, customerId, recommendation.AdviceRecordId, assignment.Id, recommendation.Id,
                            PortfolioComparison.KeyOf(today.SuitedProfiles),
                            AdviceSnapshots.Write(new SuitedProfilesChangedDetail(
                                recommendation.PublicId, today.Portfolio, names, today.SuitedProfiles)),
                            now));
                    }

                    if (settings.Names(AdviceReviewReasonKind.PortfolioWeightsChanged)
                        && PortfolioComparison.LinesDiffer(
                            before.Lines.Select(line => new ComparedLine(line.InstrumentId, line.TargetWeight)), today.Lines))
                    {
                        found.Add(AdviceReviewReason.RaisePortfolioWeightsChanged(
                            tenantId, customerId, recommendation.AdviceRecordId, assignment.Id, recommendation.Id,
                            PortfolioComparison.KeyOf(today.Lines),
                            AdviceSnapshots.Write(new PortfolioWeightsChangedDetail(recommendation.PublicId, today.Portfolio)),
                            now));
                    }

                    break;
            }
        }

        return found;
    }

    private sealed record PortfolioOfToday(
        ReasonPortfolio Portfolio, IReadOnlyList<string> SuitedProfiles, IReadOnlyList<ComparedLine> Lines);

    /// <summary>The portfolios the assignments follow, as they are now.</summary>
    private async Task<Dictionary<int, PortfolioOfToday>> PortfoliosAsync(
        IReadOnlyList<AccountPortfolioAssignment> assignments, CancellationToken cancellationToken)
    {
        var ids = assignments.Select(assignment => assignment.PortfolioId).Distinct().ToList();
        var rows = await db.Portfolios.AsNoTracking()
            .Where(portfolio => ids.Contains(portfolio.Id))
            .Select(portfolio => new
            {
                portfolio.Id,
                portfolio.PublicId,
                portfolio.Name,
                Profiles = portfolio.SuitedProfiles.Select(profile => profile.Name).ToList(),
                Lines = portfolio.Lines.Select(line => new { line.InstrumentId, line.TargetWeight }).ToList()
            })
            .ToListAsync(cancellationToken);
        var instrumentIds = rows.SelectMany(row => row.Lines).Select(line => line.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.AsNoTracking()
            .Where(instrument => instrumentIds.Contains(instrument.Id))
            .ToDictionaryAsync(instrument => instrument.Id, instrument => instrument.PublicId, cancellationToken);

        // In the order of the read of a portfolio: the firm's list, then the names that left it.
        var list = (await CurrentRiskProfiles.NamesAsync(db, assignments[0].TenantId, cancellationToken)).ToList();
        return rows.ToDictionary(row => row.Id, row => new PortfolioOfToday(
            new ReasonPortfolio(row.PublicId, row.Name),
            row.Profiles
                .OrderBy(name => list.FindIndex(entry => string.Equals(entry, name, StringComparison.OrdinalIgnoreCase)) is >= 0 and var place
                    ? place
                    : int.MaxValue)
                .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            row.Lines.Select(line => new ComparedLine(instruments[line.InstrumentId], line.TargetWeight)).ToList()));
    }
}
