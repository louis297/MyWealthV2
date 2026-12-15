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

    public static DueDiligenceReviewReason RaiseScheduledReview(
        int tenantId, int recordId, int submissionId, DateOnly dueOn, DateTimeOffset at) =>
        throw new NotImplementedException();

    public static DueDiligenceReviewReason RaiseTaxResidencyChanged(
        int tenantId, int recordId, int submissionId, int submissionNumber, TaxResidency from, TaxResidency to, DateTimeOffset at) =>
        throw new NotImplementedException();

    public static DueDiligenceReviewReason RaiseBankAccountName(
        int tenantId, int recordId, int submissionId, int nominatedBankAccountId, DateTimeOffset at) =>
        throw new NotImplementedException();

    public static DueDiligenceReviewReason RaiseScreeningMatch(
        int tenantId, int recordId, int submissionId, int hitId, DateTimeOffset at) =>
        throw new NotImplementedException();

    public static DueDiligenceReviewReason RaiseEvidenceWithdrawn(
        int tenantId, int recordId, int submissionId, int verificationId, DateTimeOffset at) =>
        throw new NotImplementedException();

    public static DueDiligenceReviewReason RaiseRiskRatingNotOnList(
        int tenantId, int recordId, int submissionId, int submissionNumber, string ratingName, DateTimeOffset at) =>
        throw new NotImplementedException();

    public static DueDiligenceReviewReason RaiseByPerson(
        int tenantId, int recordId, int submissionId, DueDiligenceActor by, string? note, DateTimeOffset at) =>
        throw new NotImplementedException();

    /// <summary>R24: closed by the approval of <paramref name="submissionId"/>, which answers it.</summary>
    public void CloseByApproval(int submissionId, DueDiligenceActor by, DateTimeOffset at) =>
        throw new NotImplementedException();
}
