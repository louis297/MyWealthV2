using System.Globalization;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-review R5 to R7: a stored line that says why the advice of a Customer should be looked at again. It belongs to the
/// Customer and is about an advice record, an assignment of an account, both or neither. The advice review check raises the
/// first nine kinds, each with a fact key that a Customer has once; a person raises
/// <see cref="AdviceReviewReasonKind.RaisedByPerson"/> with a note. Never deleted: only its status and what closed it change.
/// It is no review reason of a due diligence record, and it raises no domain event (R52).
/// </summary>
public class AdviceReviewReason : BaseAuditableEntity
{
    public const int FactKeyMaxLength = 200;

    public const int NameMaxLength = 200;

    public const int NoteMaxLength = 1000;

    public const int ClosedByMaxLength = 450;

    public const string NoteMessage = "Note is required and must be at most 1000 characters.";

    private const string AfterMark = ":after:";

    private AdviceReviewReason()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int CustomerId { get; private set; }

    public AdviceReviewReasonKind Kind { get; private set; }

    /// <summary>R7: what makes the fact this one, or null for a reason a person raises.</summary>
    public string? FactKey { get; private set; }

    /// <summary>R5: the record it is about; for <see cref="AdviceReviewReasonKind.AdviceNotInForce"/> the record that is no
    /// longer in force, as information (R19).</summary>
    public int? AdviceRecordId { get; private set; }

    /// <summary>R5: the assignment it is about.</summary>
    public int? AssignmentId { get; private set; }

    public DateTimeOffset RaisedAt { get; private set; }

    public int? RaisedByUserId { get; private set; }

    public string? RaisedByName { get; private set; }

    public string? Note { get; private set; }

    /// <summary>§6: the detail of the kind as its read returns it, written once.</summary>
    public string? DetailJson { get; private set; }

    public AdviceReviewReasonStatus Status { get; private set; }

    public AdviceReviewClosedHow? ClosedHow { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>§6: the PublicId of the caller as a text, since a SystemAdmin, who has no Tenant, ends a reason too.</summary>
    public string? ClosedBy { get; private set; }

    public string? ClosedByName { get; private set; }

    /// <summary>R26: the record whose give closed it.</summary>
    public int? ClosedByAdviceRecordId { get; private set; }

    /// <summary>R29: the decision that closed it.</summary>
    public int? ClosedByDecisionId { get; private set; }

    /// <summary>R29: the decision that closed it, while it is loaded or just made.</summary>
    public NoNewAdviceDecision? ClosedByDecision { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R11: the day the firm set for the next review of a record has come. Fact key: the record and the day.</summary>
    public static AdviceReviewReason RaiseScheduledReview(
        int tenantId, int customerId, int adviceRecordId, DateOnly dueOn, string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.ScheduledReview,
            Key(adviceRecordId, dueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), detailJson, at, adviceRecordId);

    /// <summary>R12: the fact find was written again after the advice. Fact key: the record and the number of the working
    /// version.</summary>
    public static AdviceReviewReason RaiseFactFindChanged(
        int tenantId, int customerId, int adviceRecordId, int workingVersion, string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.FactFindChanged, Key(adviceRecordId, workingVersion), detailJson, at,
            adviceRecordId);

    /// <summary>R13: the risk profile of the Customer is another one than the record rests on. Fact key: the record and the
    /// current assessment, or <c>none</c>.</summary>
    public static AdviceReviewReason RaiseRiskProfileChanged(
        int tenantId, int customerId, int adviceRecordId, int? currentAssessmentId, string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.RiskProfileChanged,
            Key(adviceRecordId, currentAssessmentId is { } id ? id : "none"), detailJson, at, adviceRecordId);

    /// <summary>R14: the risk profile is older than the firm allows. About the Customer. Fact key: the assessment.</summary>
    public static AdviceReviewReason RaiseRiskProfileAge(
        int tenantId, int customerId, int assessmentId, string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.RiskProfileAge, Key(assessmentId), detailJson, at);

    /// <summary>R15: the assessment the record rests on was withdrawn. Fact key: the record and the assessment.</summary>
    public static AdviceReviewReason RaiseAssessmentWithdrawn(
        int tenantId, int customerId, int adviceRecordId, int assessmentId, string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.AssessmentWithdrawn, Key(adviceRecordId, assessmentId), detailJson, at,
            adviceRecordId);

    /// <summary>R16: the firm states other suited profiles for the portfolio than the recommendation keeps. Fact key: the
    /// assignment, the recommendation and the names of today, as <paramref name="namesKey"/>.</summary>
    public static AdviceReviewReason RaiseSuitedProfilesChanged(
        int tenantId, int customerId, int adviceRecordId, int assignmentId, int recommendationId, string namesKey,
        string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.SuitedProfilesChanged, Key(assignmentId, recommendationId, namesKey),
            detailJson, at, adviceRecordId, assignmentId);

    /// <summary>R17: the target lines of the portfolio are not those the recommendation keeps. Fact key: the assignment, the
    /// recommendation and the lines of today, as <paramref name="linesKey"/>.</summary>
    public static AdviceReviewReason RaisePortfolioWeightsChanged(
        int tenantId, int customerId, int adviceRecordId, int assignmentId, int recommendationId, string linesKey,
        string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.PortfolioWeightsChanged, Key(assignmentId, recommendationId, linesKey),
            detailJson, at, adviceRecordId, assignmentId);

    /// <summary>R18: an assignment that names no advice. Fact key: the assignment.</summary>
    public static AdviceReviewReason RaiseAssignedWithoutAdvice(
        int tenantId, int customerId, int assignmentId, string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.AssignedWithoutAdvice, Key(assignmentId), detailJson, at,
            assignmentId: assignmentId);

    /// <summary>R19: an assignment on advice that was replaced or withdrawn. About the assignment; the record is information. Fact
    /// key: the assignment and the record.</summary>
    public static AdviceReviewReason RaiseAdviceNotInForce(
        int tenantId, int customerId, int adviceRecordId, int assignmentId, string detailJson, DateTimeOffset at) =>
        Raise(tenantId, customerId, AdviceReviewReasonKind.AdviceNotInForce, Key(assignmentId, adviceRecordId), detailJson, at,
            adviceRecordId, assignmentId);

    /// <summary>R20: a person says why the advice should be looked at again, with a note of 1 to 1,000 characters once trimmed.
    /// About the Customer. No fact key: each is written.</summary>
    public static AdviceReviewReason RaiseByPerson(
        int tenantId, int customerId, AdvicePerson by, string? note, DateTimeOffset at)
    {
        var reason = Raise(tenantId, customerId, AdviceReviewReasonKind.RaisedByPerson, null, null, at);
        reason.RaisedByUserId = by.Id;
        reason.RaisedByName = by.Name;
        reason.Note = IsNote(note) ? note!.Trim() : throw new DomainException(NoteMessage);
        return reason;
    }

    /// <summary>R7: gives this new reason a key of its own, which names the closed reason <paramref name="earlierId"/> of the same
    /// fact: that one does not count any more.</summary>
    public void Follow(int earlierId) =>
        FactKey = Key(FactKey!.Split(AfterMark)[0] + AfterMark + earlierId.ToString(CultureInfo.InvariantCulture));

    /// <summary>R20: 1 to 1,000 characters once trimmed.</summary>
    public static bool IsNote(string? note) => note?.Trim() is { Length: > 0 and <= NoteMaxLength };

    /// <summary>R26: the give of an advice record closes it.</summary>
    public void CloseByNewAdvice(int adviceRecordId, AdviceReviewCloser by, DateTimeOffset at)
    {
        Close(AdviceReviewClosedHow.NewAdvice, by, at);
        ClosedByAdviceRecordId = adviceRecordId;
    }

    /// <summary>R27: a person added an advice line to the assignment it is about.</summary>
    public void CloseByAdviceLinked(AdviceReviewCloser by, DateTimeOffset at) =>
        Close(AdviceReviewClosedHow.AdviceLinked, by, at);

    /// <summary>R28: the record was withdrawn, or the assignment removed.</summary>
    public void CloseAsEnded(AdviceReviewCloser by, DateTimeOffset at) => Close(AdviceReviewClosedHow.Ended, by, at);

    /// <summary>R29: a no-new-advice decision names it. Only <see cref="NoNewAdviceDecision.Decide"/> calls it.</summary>
    internal void CloseByDecision(NoNewAdviceDecision decision, AdviceReviewCloser by, DateTimeOffset at)
    {
        Close(AdviceReviewClosedHow.Decision, by, at);
        ClosedByDecision = decision;
    }

    /// <summary>R5: a closed reason never opens again, and is closed once.</summary>
    private void Close(AdviceReviewClosedHow how, AdviceReviewCloser by, DateTimeOffset at)
    {
        if (Status != AdviceReviewReasonStatus.Open)
        {
            throw new DomainException("The advice review reason is closed.");
        }

        Status = AdviceReviewReasonStatus.Closed;
        ClosedHow = how;
        ClosedAt = at;
        ClosedBy = by.Id;
        ClosedByName = by.Name;
    }

    private static AdviceReviewReason Raise(
        int tenantId,
        int customerId,
        AdviceReviewReasonKind kind,
        string? factKey,
        string? detailJson,
        DateTimeOffset at,
        int? adviceRecordId = null,
        int? assignmentId = null) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            Kind = kind,
            FactKey = factKey,
            AdviceRecordId = adviceRecordId,
            AssignmentId = assignmentId,
            DetailJson = detailJson,
            RaisedAt = at,
            Status = AdviceReviewReasonStatus.Open
        };

    /// <summary>R7: a fact key joins internal ids, days and hashes.</summary>
    private static string Key(params object[] parts) =>
        string.Join(':', parts.Select(part => Convert.ToString(part, CultureInfo.InvariantCulture)));
}
