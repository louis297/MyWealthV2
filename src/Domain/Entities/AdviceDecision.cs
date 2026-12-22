using MyWealthV2.Domain.AdviceRecords;

namespace MyWealthV2.Domain.Entities;

/// <summary>Advice-records R32, R33: one decision of the Customer on a given record, as a person of the firm heard it. Created
/// whole and never changed; a correction is another line.</summary>
public class AdviceDecision : BaseAuditableEntity
{
    public const string OutcomeMessage = "Outcome is required and must be Accepted, Declined or AcceptedInPart.";

    public const string DecidedOnMessage =
        "DecidedOn is required and must be a date from the day the advice was given to the day after the current UTC day.";

    public const string UnderstandingMessage = "Understanding is required and must be at most 2000 characters.";

    public const string NoteMessage = "Note is required for AcceptedInPart and must be at most 2000 characters.";

    private AdviceDecision()
    {
    }

    public int TenantId { get; private set; }

    public int AdviceRecordId { get; private set; }

    public AdviceOutcome Outcome { get; private set; }

    public DateOnly DecidedOn { get; private set; }

    public AdviceChannel Channel { get; private set; }

    /// <summary>What the person did to check that the Customer understood; not that the Customer did (R48).</summary>
    public string Understanding { get; private set; } = null!;

    public string? Note { get; private set; }

    public int RecordedByUserId { get; private set; }

    public string RecordedByName { get; private set; } = null!;

    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>R32: the refusals of the two texts, each at its key.</summary>
    public static IReadOnlyList<AdviceRefusal> TextRefusals(AdviceOutcome? outcome, string? understanding, string? note)
    {
        var refusals = new List<AdviceRefusal>();
        if (AdviceRecordContent.Normalise(understanding) is not { Length: <= AdviceRecordContent.TextMaxLength })
        {
            refusals.Add(new AdviceRefusal(nameof(Understanding), UnderstandingMessage));
        }

        if (AdviceRecordContent.Normalise(note) is { } text
                ? text.Length > AdviceRecordContent.TextMaxLength
                : outcome == AdviceOutcome.AcceptedInPart)
        {
            refusals.Add(new AdviceRefusal(nameof(Note), NoteMessage));
        }

        return refusals;
    }

    internal static AdviceDecision Create(
        int tenantId,
        AdviceOutcome outcome,
        DateOnly decidedOn,
        AdviceChannel channel,
        string? understanding,
        string? note,
        AdvicePerson by,
        DateTimeOffset recordedAt) => new()
    {
        TenantId = tenantId,
        Outcome = outcome,
        DecidedOn = decidedOn,
        Channel = channel,
        Understanding = AdviceRecordContent.Normalise(understanding)!,
        Note = AdviceRecordContent.Normalise(note),
        RecordedByUserId = by.Id,
        RecordedByName = by.Name,
        RecordedAt = recordedAt
    };
}
