namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-decision R30 to R32: a mark a TenantAdmin sets on a Customer, with a reason, in force until a
/// TenantAdmin lifts it. It keeps who set it and who lifted it, each with the name as it was. Never changed otherwise and
/// never deleted. No domain event (R45).
/// </summary>
public class CustomerRestriction : BaseAuditableEntity
{
    public const int ReasonMaxLength = 1000;

    public const int NoteMaxLength = 1000;

    public const string ReasonMessage = "Reason is required and must be at most 1000 characters.";

    public const string NoteMessage = "Note is required and must be at most 1000 characters.";

    public const string LiftedMessage = "The restriction is already lifted.";

    public const string AlreadyRestrictedMessage = "The customer is already restricted.";

    private CustomerRestriction()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public string Reason { get; private set; } = null!;

    public int SetByUserId { get; private set; }

    public string SetByName { get; private set; } = null!;

    public DateTimeOffset SetAt { get; private set; }

    public int? LiftedByUserId { get; private set; }

    public string? LiftedByName { get; private set; }

    public DateTimeOffset? LiftedAt { get; private set; }

    public string? LiftNote { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R32: not lifted.</summary>
    public bool InForce => LiftedAt is null;

    /// <summary>R30: a restriction in force, with the reason trimmed.</summary>
    public static CustomerRestriction Set(
        int tenantId,
        int customerId,
        string? reason,
        int setByUserId,
        string setByName,
        DateTimeOffset setAt,
        Guid? publicId = null) =>
        new()
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            Reason = Text(reason, ReasonMaxLength) ?? throw new DomainException(ReasonMessage),
            SetByUserId = setByUserId,
            SetByName = setByName,
            SetAt = setAt
        };

    /// <summary>R31: lifts it with who, when and the note, trimmed. Refuses a restriction that is already lifted.</summary>
    public void Lift(int liftedByUserId, string liftedByName, DateTimeOffset liftedAt, string? note)
    {
        if (!InForce)
        {
            throw new DomainException(LiftedMessage);
        }

        LiftNote = Text(note, NoteMaxLength) ?? throw new DomainException(NoteMessage);
        LiftedByUserId = liftedByUserId;
        LiftedByName = liftedByName;
        LiftedAt = liftedAt;
    }

    /// <summary>The text trimmed when it is 1 to <paramref name="maxLength"/> characters, else null.</summary>
    public static string? Text(string? text, int maxLength) =>
        text?.Trim() is { Length: > 0 } trimmed && trimmed.Length <= maxLength ? trimmed : null;
}
