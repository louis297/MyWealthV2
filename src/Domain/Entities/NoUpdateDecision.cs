using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-review R25 to R28: the statement of one person of the firm that they reviewed what the firm holds about
/// a Customer and that nothing needs to be updated, with a note. It closes the reasons it names, keeps the approved
/// submission of that moment, and is never changed and never deleted. No domain event (R43).
/// </summary>
public class NoUpdateDecision : BaseAuditableEntity
{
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
}
