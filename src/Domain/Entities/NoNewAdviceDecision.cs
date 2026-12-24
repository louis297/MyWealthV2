using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-review R29 to R32: the statement of one person of the firm that they looked at the advice of a Customer again and gave
/// the Customer no new advice, with a note. It closes the reasons it names, keeps the fact find version and the assessment that
/// the person had in front of them, and is never changed and never deleted. It is no advice. No domain event (R52).
/// </summary>
public class NoNewAdviceDecision : BaseAuditableEntity
{
    public const int MaxReasons = 50;

    public const int NoteMaxLength = 2000;

    public const string ReasonsMessage = "Reasons must name open advice review reasons of this customer.";

    public const string NothingToReviewMessage = "Name a reason, or give the customer advice first.";

    public const string StillNotInForceMessage =
        "An account that follows advice no longer in force is settled on the account: link it to advice in force, or say there why it follows none.";

    public const string NoteMessage = "Note is required and must be at most 2000 characters.";

    private NoNewAdviceDecision()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int CustomerId { get; private set; }

    public int DecidedByUserId { get; private set; }

    public string DecidedByName { get; private set; } = null!;

    public DateTimeOffset DecidedAt { get; private set; }

    public string Note { get; private set; } = null!;

    /// <summary>R31: the working version of the fact find of that moment, or null for a Customer with none.</summary>
    public int? FactFindVersionId { get; private set; }

    /// <summary>R31: the current assessment of that moment, or null for a Customer with none.</summary>
    public int? AssessmentId { get; private set; }

    /// <summary>R29: the decision of <paramref name="by"/>, which closes each of <paramref name="reasons"/> as
    /// <paramref name="closer"/>; an assignment on advice that is still not in force is refused. With no reason it is taken only for a Customer who
    /// <paramref name="hasAdviceLookedAt"/> (R6).</summary>
    public static NoNewAdviceDecision Decide(
        int tenantId,
        int customerId,
        AdvicePerson by,
        AdviceReviewCloser closer,
        string? note,
        DateTimeOffset at,
        IReadOnlyCollection<(AdviceReviewReason Reason, bool StillNotInForce)> reasons,
        bool hasAdviceLookedAt,
        int? factFindVersionId,
        int? assessmentId)
    {
        if (reasons.Count > MaxReasons
            || reasons.Select(entry => entry.Reason).Distinct().Count() != reasons.Count
            || reasons.Any(entry =>
                entry.Reason.CustomerId != customerId || entry.Reason.Status != AdviceReviewReasonStatus.Open))
        {
            throw new DomainException(ReasonsMessage);
        }

        // R29: a line on the account answers it, and nothing raises it again while the same line stands.
        if (reasons.Any(entry => entry.Reason.Kind == AdviceReviewReasonKind.AdviceNotInForce && entry.StillNotInForce))
        {
            throw new DomainException(StillNotInForceMessage);
        }

        if (reasons.Count == 0 && !hasAdviceLookedAt)
        {
            throw new DomainException(NothingToReviewMessage);
        }

        if (!IsNote(note))
        {
            throw new DomainException(NoteMessage);
        }

        var decision = new NoNewAdviceDecision
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            DecidedByUserId = by.Id,
            DecidedByName = by.Name,
            DecidedAt = at,
            Note = note!.Trim(),
            FactFindVersionId = factFindVersionId,
            AssessmentId = assessmentId
        };
        foreach (var (reason, _) in reasons)
        {
            reason.CloseByDecision(decision, closer, at);
        }

        return decision;
    }

    /// <summary>R29: 1 to 2,000 characters once trimmed.</summary>
    public static bool IsNote(string? note) => note?.Trim() is { Length: > 0 and <= NoteMaxLength };
}
