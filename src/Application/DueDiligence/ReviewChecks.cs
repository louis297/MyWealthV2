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
    public virtual async Task<IReadOnlyList<DueDiligenceReviewReason>> CheckAsync(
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
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.RestsOn)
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

        var tenant = await ReviewReader.TenantAsync(db, record.TenantId, cancellationToken);

        // R10: the day the firm set has come.
        var dates = ReviewReader.Dates(
            tenant, approved, await ReviewReader.LatestNoUpdateAtAsync(db, recordId, cancellationToken));
        if (ReviewSchedule.IsDue(dates.NextReviewOn, today))
        {
            Raise(DueDiligenceReviewReason.RaiseScheduledReview(record.TenantId, recordId, approved.Id, dates.NextReviewOn!.Value, now));
        }

        // R11: the tax residency is not the one the approval was shown. An approval that kept no indicators raises none.
        if (tenant.Review.Names(ReviewReasonKind.TaxResidencyChanged) && approved.ShownTaxResidencyOverseas is { } shownOverseas)
        {
            var shown = shownOverseas ? TaxResidency.Overseas : TaxResidency.NewZealand;
            var residency = await db.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking()
                .Where(profile => profile.UserId == record.CustomerId)
                .Select(profile => (TaxResidency?)profile.TaxResidency)
                .SingleOrDefaultAsync(cancellationToken) ?? TaxResidency.NewZealand;
            if (residency != shown)
            {
                Raise(DueDiligenceReviewReason.RaiseTaxResidencyChanged(
                    record.TenantId, recordId, approved.Id, approved.Number, shown, residency, now));
            }
        }

        // R12: a nominated bank account, Pending or Verified, whose name does not hold the family name.
        if (tenant.Review.Names(ReviewReasonKind.BankAccountName))
        {
            // Due-diligence-entities R35: the legal name of an entity, and for a trust a trustee's family name too.
            var names = record.AccountNamesOf(approved);
            var accounts = await db.NominatedBankAccounts.IgnoreQueryFilters().AsNoTracking()
                .Where(account => account.CustomerId == record.CustomerId
                                  && (account.Status == NominatedBankAccountStatus.Pending
                                      || account.Status == NominatedBankAccountStatus.Verified))
                .OrderBy(account => account.Id)
                .Select(account => new { account.Id, account.AccountName })
                .ToListAsync(cancellationToken);
            foreach (var account in accounts.Where(account => !AccountNameComparison.HoldsAny(account.AccountName, names)))
            {
                Raise(DueDiligenceReviewReason.RaiseBankAccountName(record.TenantId, recordId, approved.Id, account.Id, now));
            }
        }

        // R13: a hit of a person of the record marked as a match after the approval. A match the approval was shown
        // raises none.
        var personIds = record.Parties.Where(party => party.Kind == PartyKind.Person).Select(party => party.Id).ToList();
        var approvedAt = approved.DecidedAt!.Value;
        var matches = await db.ScreeningHits.IgnoreQueryFilters().AsNoTracking()
            .Where(hit => hit.RecordId == recordId
                          && personIds.Contains(hit.PartyId)
                          && hit.Status == ScreeningHitStatus.Match
                          && hit.Actions
                              .Where(action => action.Action == ScreeningHitActionKind.Matched)
                              .Max(action => (DateTimeOffset?)action.At) > approvedAt)
            .OrderBy(hit => hit.Id)
            .Select(hit => hit.Id)
            .ToListAsync(cancellationToken);
        foreach (var hit in matches)
        {
            Raise(DueDiligenceReviewReason.RaiseScreeningMatch(record.TenantId, recordId, approved.Id, hit, now));
        }

        // R14: a verification the approved submission rests on was withdrawn.
        var restsOn = approved.RestsOn.Select(row => row.VerificationId).ToList();
        var withdrawn = await db.IdentityVerifications.IgnoreQueryFilters().AsNoTracking()
            .Where(verification => restsOn.Contains(verification.Id) && verification.WithdrawnAt != null)
            .OrderBy(verification => verification.Id)
            .Select(verification => verification.Id)
            .ToListAsync(cancellationToken);
        foreach (var verification in withdrawn)
        {
            Raise(DueDiligenceReviewReason.RaiseEvidenceWithdrawn(record.TenantId, recordId, approved.Id, verification, now));
        }

        // R16b; due-diligence-reliance R21: a verification by reliance in force that the approval rests on, whose
        // arrangement has ended and whose records were not received.
        var ended = await db.IdentityVerifications.IgnoreQueryFilters().AsNoTracking()
            .Where(verification => restsOn.Contains(verification.Id)
                                   && verification.Method == VerificationMethod.Reliance
                                   && verification.WithdrawnAt == null
                                   && verification.RecordsReceivedOn == null)
            .Join(db.RelianceArrangements.IgnoreQueryFilters().Where(arrangement => arrangement.EndedAt != null),
                verification => verification.RelianceArrangementId,
                arrangement => (int?)arrangement.Id,
                (verification, arrangement) => new { verification.Id, Arrangement = arrangement.Id })
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        foreach (var row in ended)
        {
            Raise(DueDiligenceReviewReason.RaiseRelianceEnded(record.TenantId, recordId, approved.Id, row.Id, row.Arrangement, now));
        }

        // R15: the rating the approval kept is the name of no rating of the Tenant's list.
        if (tenant.RiskRatingNamed(approved.RiskRatingName) is null)
        {
            Raise(DueDiligenceReviewReason.RaiseRiskRatingNotOnList(
                record.TenantId, recordId, approved.Id, approved.Number, approved.RiskRatingName!, now));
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
