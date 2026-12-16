namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-file-and-register R4 to R6: the statement of a TenantAdmin that a Customer stopped being a customer of
/// the firm on a day, with a note. It belongs to a Customer, not to a due diligence record. In force until a TenantAdmin
/// withdraws it; it keeps who stated it and who withdrew it, each with the name as it was. Nothing of it changes but its
/// withdrawal, and it is never deleted. No domain event.
/// </summary>
public class BusinessRelationshipEnd : BaseAuditableEntity
{
    public const int NoteMaxLength = 1000;

    public const string NoteMessage = "Note is required and must be at most 1000 characters.";

    public const string EndedOnMessage =
        "EndedOn must be a day from the day the customer was created to the day after the current day.";

    public const string InForceMessage = "The end of the business relationship is already recorded.";

    public const string WithdrawnMessage = "The end of the business relationship is already withdrawn.";

    public const string OpenAccountMessage =
        "The customer has an open account. Close every account before the end of the business relationship is recorded.";

    private BusinessRelationshipEnd()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public DateOnly EndedOn { get; private set; }

    public string Note { get; private set; } = null!;

    public int RecordedByUserId { get; private set; }

    public string RecordedByName { get; private set; } = null!;

    public DateTimeOffset RecordedAt { get; private set; }

    public int? WithdrawnByUserId { get; private set; }

    public string? WithdrawnByName { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public string? WithdrawalNote { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R4: not withdrawn.</summary>
    public bool InForce => WithdrawnAt is null;

    /// <summary>R5: an end in force, with the note trimmed.</summary>
    public static BusinessRelationshipEnd State(
        int tenantId,
        int customerId,
        DateOnly endedOn,
        string? note,
        int recordedByUserId,
        string recordedByName,
        DateTimeOffset recordedAt,
        Guid? publicId = null) =>
        new()
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            EndedOn = endedOn,
            Note = Text(note, NoteMaxLength) ?? throw new DomainException(NoteMessage),
            RecordedByUserId = recordedByUserId,
            RecordedByName = recordedByName,
            RecordedAt = recordedAt
        };

    /// <summary>R6: withdraws it with who, when and the note, trimmed. Refuses an end that is already withdrawn.</summary>
    public void Withdraw(int withdrawnByUserId, string withdrawnByName, DateTimeOffset withdrawnAt, string? note)
    {
        if (!InForce)
        {
            throw new DomainException(WithdrawnMessage);
        }

        WithdrawalNote = Text(note, NoteMaxLength) ?? throw new DomainException(NoteMessage);
        WithdrawnByUserId = withdrawnByUserId;
        WithdrawnByName = withdrawnByName;
        WithdrawnAt = withdrawnAt;
    }

    /// <summary>The text trimmed when it is 1 to <paramref name="maxLength"/> characters, else null.</summary>
    public static string? Text(string? text, int maxLength) =>
        text?.Trim() is { Length: > 0 } trimmed && trimmed.Length <= maxLength ? trimmed : null;
}
