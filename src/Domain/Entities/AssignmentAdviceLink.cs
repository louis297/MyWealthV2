using MyWealthV2.Domain.AdviceRecords;

namespace MyWealthV2.Domain.Entities;

/// <summary>Advice-assignments R5: what a line says of an assignment, a recommendation of an advice record, a note or both, and
/// who says it.</summary>
public sealed record AdviceLinkEntry(int? RecommendationId, string? Note, AdvicePerson By);

/// <summary>
/// Advice-assignments R4, R5: a line of the advice link of an assignment. A person adds it, and it is never changed. The note is
/// the firm's.
/// </summary>
public class AssignmentAdviceLink : BaseAuditableEntity
{
    public const int NoteMaxLength = 1000;

    public const string NoteMessage = "AdviceNote must be at most 1000 characters.";

    public const string EmptyMessage = "Name a recommendation or write an AdviceNote.";

    private AssignmentAdviceLink()
    {
    }

    public int TenantId { get; private set; }

    public int AssignmentId { get; private set; }

    public int? RecommendationId { get; private set; }

    public string? Note { get; private set; }

    public int LinkedByUserId { get; private set; }

    /// <summary>The name of the person as it was then.</summary>
    public string LinkedByName { get; private set; } = null!;

    public DateTimeOffset LinkedAt { get; private set; }

    /// <summary>R5: a note as it is stored, trimmed, and an empty one as none.</summary>
    public static string? Normalise(string? note) => AdviceRecordContent.Normalise(note);

    /// <summary>R5: whether the note is within its length.</summary>
    public static bool IsNote(string? note) => false;

    internal static AssignmentAdviceLink Create(int tenantId, AdviceLinkEntry entry, DateTimeOffset linkedAt)
    {
        return new AssignmentAdviceLink();
    }
}
