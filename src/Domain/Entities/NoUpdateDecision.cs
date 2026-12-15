using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-review R25 to R28: the statement of one person of the firm that they reviewed what the firm holds about
/// a Customer and that nothing needs to be updated, with a note. It closes the reasons it names, keeps the approved
/// submission of that moment, and is never changed and never deleted. No domain event (R43).
/// </summary>
public class NoUpdateDecision : BaseAuditableEntity
{
    public const int MaxReasons = 50;

    public const string ReasonsMessage = "Reasons must name open review reasons of this record.";

    public const string MatchStandsMessage =
        "A screening match is closed by the approval of a new submission, or by a no-update decision once the hit is no longer a match.";

    private NoUpdateDecision()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    /// <summary>The approved submission of that moment: what the decision left unchanged.</summary>
    public int SubmissionId { get; private set; }

    public int DecidedByUserId { get; private set; }

    public string DecidedByName { get; private set; } = null!;

    public DateTimeOffset DecidedAt { get; private set; }

    public string Note { get; private set; } = null!;

    /// <summary>R25 to R27: the decision of <paramref name="by"/>, which closes each of <paramref name="reasons"/>; a
    /// match whose hit stands is refused.</summary>
    public static NoUpdateDecision Decide(
        int tenantId,
        int recordId,
        int submissionId,
        DueDiligenceActor by,
        string? note,
        DateTimeOffset at,
        IReadOnlyCollection<(DueDiligenceReviewReason Reason, bool MatchStands)> reasons)
    {
        if (reasons.Count is 0 or > MaxReasons
            || reasons.Select(entry => entry.Reason).Distinct().Count() != reasons.Count
            || reasons.Any(entry => entry.Reason.RecordId != recordId || entry.Reason.Status != ReviewReasonStatus.Open))
        {
            throw new DomainException(ReasonsMessage);
        }

        // R27: a match is not closed by one person while the hit is a match.
        if (reasons.Any(entry => entry.Reason.Kind == ReviewReasonKind.ScreeningMatch && entry.MatchStands))
        {
            throw new DomainException(MatchStandsMessage);
        }

        var decision = new NoUpdateDecision
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            RecordId = recordId,
            SubmissionId = submissionId,
            DecidedByUserId = by.UserId,
            DecidedByName = by.Name,
            DecidedAt = at,
            Note = DueDiligenceRecord.Text(note, DueDiligenceRecord.NoteMaxLength)
                   ?? throw new DomainException(DueDiligenceRecord.NoteMessage)
        };
        foreach (var (reason, _) in reasons)
        {
            reason.CloseByNoUpdate(decision, by, at);
        }

        return decision;
    }
}
