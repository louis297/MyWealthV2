using System.Globalization;
using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-review R4 to R6: a stored line that says why an approved due diligence record should be looked at
/// again. It belongs to the record and keeps the approved submission of the moment it was raised. The review check
/// raises the first six kinds, each with a fact key that a record has once for its life; a person raises
/// <see cref="ReviewReasonKind.RaisedByPerson"/> with a note. Never deleted: only its status and what closed it change.
/// No domain event (R43).
/// </summary>
public class DueDiligenceReviewReason : BaseAuditableEntity
{
    public const int FactKeyMaxLength = 100;

    public const int NameMaxLength = 200;

    public const string ClosedMessage = "The review reason is closed.";

    /// <summary>R3: a write of the review of a Customer whose record is not approved.</summary>
    public const string NotApprovedMessage = "The customer has no approved due diligence record.";

    private DueDiligenceReviewReason()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    public ReviewReasonKind Kind { get; private set; }

    /// <summary>R6: what makes the fact this one, or null for a reason a person raises.</summary>
    public string? FactKey { get; private set; }

    /// <summary>R5: the approved submission when the reason was raised.</summary>
    public int SubmissionId { get; private set; }

    public DateTimeOffset RaisedAt { get; private set; }

    public int? RaisedByUserId { get; private set; }

    public string? RaisedByName { get; private set; }

    public string? Note { get; private set; }

    /// <summary>R10: the day of the scheduled review.</summary>
    public DateOnly? DueOn { get; private set; }

    /// <summary>R11: the residency the approval was shown.</summary>
    public TaxResidency? ResidencyFrom { get; private set; }

    /// <summary>R11: the residency when the reason was raised.</summary>
    public TaxResidency? ResidencyTo { get; private set; }

    /// <summary>R12.</summary>
    public int? NominatedBankAccountId { get; private set; }

    /// <summary>R13.</summary>
    public int? HitId { get; private set; }

    /// <summary>R14.</summary>
    public int? VerificationId { get; private set; }

    /// <summary>R15: the name of the rating the approval kept.</summary>
    public string? RiskRatingName { get; private set; }

    /// <summary>R16a; account-monitoring R23: the alert a person closed as not explained.</summary>
    public int? AlertId { get; private set; }

    /// <summary>R16b; due-diligence-reliance R21: the arrangement that ended.</summary>
    public int? RelianceArrangementId { get; private set; }

    public ReviewReasonStatus Status { get; private set; }

    public ReviewClosedHow? ClosedHow { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public int? ClosedByUserId { get; private set; }

    public string? ClosedByName { get; private set; }

    /// <summary>R24: the submission whose approval closed it.</summary>
    public int? ClosedBySubmissionId { get; private set; }

    /// <summary>R25: the id of the no-update decision that closed it.</summary>
    public int? ClosedByDecisionId { get; private set; }

    /// <summary>R25: the no-update decision that closed it, while it is loaded or just made.</summary>
    public NoUpdateDecision? ClosedByDecision { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R10: the day the firm set for the next review has come. Fact key: the day.</summary>
    public static DueDiligenceReviewReason RaiseScheduledReview(
        int tenantId, int recordId, int submissionId, DateOnly dueOn, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.ScheduledReview,
            dueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), at);
        reason.DueOn = dueOn;
        return reason;
    }

    /// <summary>R11: the tax residency is not the one the approval was shown. Fact key: the number of the approved
    /// submission and the residency now.</summary>
    public static DueDiligenceReviewReason RaiseTaxResidencyChanged(
        int tenantId, int recordId, int submissionId, int submissionNumber, TaxResidency from, TaxResidency to, DateTimeOffset at)
    {
        if (from == to || !Enum.IsDefined(from) || !Enum.IsDefined(to))
        {
            throw new DomainException("A changed tax residency has two different residencies.");
        }

        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.TaxResidencyChanged,
            $"{submissionNumber.ToString(CultureInfo.InvariantCulture)}:{to}", at);
        reason.ResidencyFrom = from;
        reason.ResidencyTo = to;
        return reason;
    }

    /// <summary>R16a; account-monitoring R23: a person closed an alert as not explained. Fact key: the alert. It names
    /// no person: the person is on the alert.</summary>
    public static DueDiligenceReviewReason RaiseForAlert(
        int tenantId, int recordId, int submissionId, int alertId, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.MonitoringAlert,
            alertId.ToString(CultureInfo.InvariantCulture), at);
        reason.AlertId = alertId;
        return reason;
    }

    /// <summary>R12: a nominated bank account whose name does not hold the family name. Fact key: the account.</summary>
    public static DueDiligenceReviewReason RaiseBankAccountName(
        int tenantId, int recordId, int submissionId, int nominatedBankAccountId, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.BankAccountName, Key(nominatedBankAccountId), at);
        reason.NominatedBankAccountId = nominatedBankAccountId;
        return reason;
    }

    /// <summary>R13: a hit marked as a match after the approval. Fact key: the hit.</summary>
    public static DueDiligenceReviewReason RaiseScreeningMatch(
        int tenantId, int recordId, int submissionId, int hitId, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.ScreeningMatch, Key(hitId), at);
        reason.HitId = hitId;
        return reason;
    }

    /// <summary>R14: a verification the approved submission rests on was withdrawn. Fact key: the verification.</summary>
    public static DueDiligenceReviewReason RaiseEvidenceWithdrawn(
        int tenantId, int recordId, int submissionId, int verificationId, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.EvidenceWithdrawn, Key(verificationId), at);
        reason.VerificationId = verificationId;
        return reason;
    }

    /// <summary>R16b; due-diligence-reliance R21: the arrangement of a verification by reliance that the approved
    /// submission rests on has ended, and its records never came. Fact key: the verification.</summary>
    public static DueDiligenceReviewReason RaiseRelianceEnded(
        int tenantId, int recordId, int submissionId, int verificationId, int arrangementId, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.RelianceEnded, Key(verificationId), at);
        reason.VerificationId = verificationId;
        reason.RelianceArrangementId = arrangementId;
        return reason;
    }

    /// <summary>R15: the rating the approval kept is not on the Tenant's list. Fact key: the number of the approved
    /// submission.</summary>
    public static DueDiligenceReviewReason RaiseRiskRatingNotOnList(
        int tenantId, int recordId, int submissionId, int submissionNumber, string ratingName, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.RiskRatingNotOnList, Key(submissionNumber), at);
        reason.RiskRatingName = ratingName;
        return reason;
    }

    /// <summary>R16: a person says why the record should be looked at again, with a note of 1 to 1,000 characters once
    /// trimmed. No fact key: each is written.</summary>
    public static DueDiligenceReviewReason RaiseByPerson(
        int tenantId, int recordId, int submissionId, DueDiligenceActor by, string? note, DateTimeOffset at)
    {
        var reason = Raise(tenantId, recordId, submissionId, ReviewReasonKind.RaisedByPerson, null, at);
        reason.RaisedByUserId = by.UserId;
        reason.RaisedByName = by.Name;
        reason.Note = DueDiligenceRecord.Text(note, DueDiligenceRecord.NoteMaxLength)
                      ?? throw new DomainException(DueDiligenceRecord.NoteMessage);
        return reason;
    }

    /// <summary>R24: closed by the approval of <paramref name="submissionId"/>, which answers it.</summary>
    public void CloseByApproval(int submissionId, DueDiligenceActor by, DateTimeOffset at)
    {
        Close(ReviewClosedHow.Approval, by, at);
        ClosedBySubmissionId = submissionId;
    }

    /// <summary>R25: closed by <paramref name="decision"/>, which names it.</summary>
    public void CloseByNoUpdate(NoUpdateDecision decision, DueDiligenceActor by, DateTimeOffset at)
    {
        Close(ReviewClosedHow.NoUpdate, by, at);
        ClosedByDecision = decision;
    }

    private void Close(ReviewClosedHow how, DueDiligenceActor by, DateTimeOffset at)
    {
        if (Status != ReviewReasonStatus.Open)
        {
            throw new DomainException(ClosedMessage);
        }

        Status = ReviewReasonStatus.Closed;
        ClosedHow = how;
        ClosedAt = at;
        ClosedByUserId = by.UserId;
        ClosedByName = by.Name;
    }

    private static DueDiligenceReviewReason Raise(
        int tenantId, int recordId, int submissionId, ReviewReasonKind kind, string? factKey, DateTimeOffset at) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            RecordId = recordId,
            SubmissionId = submissionId,
            Kind = kind,
            FactKey = factKey,
            RaisedAt = at,
            Status = ReviewReasonStatus.Open
        };

    private static string Key(int id) => id.ToString(CultureInfo.InvariantCulture);
}
