using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-reliance R5 to R10: the Tenant's record of its arrangement with one other firm under which customer
/// due diligence is done by someone else. It belongs to the Tenant, not to a Customer. A direction and a basis fixed at
/// the create, the other firm, the day the two agreed and a note, who wrote it with the name as it was, and when. In
/// force until it is ended; an end is not undone, and it is never deleted. The platform checks nothing about the other
/// firm (R4). No domain event.
/// </summary>
public class RelianceArrangement : BaseAuditableEntity
{
    public const int FirmNameMaxLength = 200;

    public const int RegistrationMaxLength = 100;

    public const int NoteMaxLength = 2000;

    public const int EndNoteMaxLength = 1000;

    public const int NameMaxLength = 200;

    /// <summary>R8: arrangements a Tenant holds, in force or ended.</summary>
    public const int MaxPerTenant = 500;

    public const string DirectionMessage = "Direction must be Inward or Outward.";

    public const string BasisMessage = "Basis must be ReportingEntity, OverseasEquivalent, BusinessGroupMember or Agent.";

    public const string OutwardOverseasMessage = "An outward arrangement is not of the basis OverseasEquivalent.";

    public const string FirmNameMessage = "FirmName is required and must be at most 200 characters.";

    public const string CountryMessage = "Country is required and must be a country code.";

    public const string OverseasNewZealandMessage =
        "An overseas equivalent is resident in another country than New Zealand.";

    public const string RegistrationMessage = "Registration must be 1 to 100 characters when it is given.";

    public const string AgreedOnMessage =
        "AgreedOn is required and must be a day from 1900-01-01 to the day after the current day.";

    public const string NoteMessage =
        "Note is required for an inward arrangement and must be at most 2,000 characters.";

    public const string ArrangementsMessage = "A tenant holds at most 500 reliance arrangements.";

    public const string EndedMessage = "The reliance arrangement has ended.";

    public const string EndedOnMessage =
        "EndedOn is required and must be a day from the day agreed to the day after the current day.";

    public const string EndNoteMessage = "Note is required and must be at most 1,000 characters.";

    public static readonly DateOnly EarliestDay = new(1900, 1, 1);

    private RelianceArrangement()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public RelianceDirection Direction { get; private set; }

    public RelianceBasis Basis { get; private set; }

    /// <summary>The legal name of the other firm, stored as typed.</summary>
    public string FirmName { get; private set; } = null!;

    /// <summary>Where the other firm is resident, an ISO 3166-1 alpha-2 code, upper case.</summary>
    public string Country { get; private set; } = null!;

    public string? Registration { get; private set; }

    public DateOnly AgreedOn { get; private set; }

    public string? Note { get; private set; }

    public int CreatedByUserId { get; private set; }

    public string CreatedByName { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateOnly? EndedOn { get; private set; }

    public int? EndedByUserId { get; private set; }

    public string? EndedByName { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public string? EndNote { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R5, R10: not ended.</summary>
    public bool InForce => EndedAt is null;

    public RelianceArrangementStatus Status => throw new NotImplementedException();

    /// <summary>R7, R8: what the five fields of the other firm break, for <paramref name="direction"/> and
    /// <paramref name="basis"/>, with <paramref name="today"/> the current UTC day. Each refusal names the field and the
    /// rule, never the value.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        RelianceDirection direction,
        RelianceBasis basis,
        string? firmName,
        string? country,
        string? registration,
        DateOnly? agreedOn,
        string? note,
        DateOnly today) =>
        throw new NotImplementedException();

    /// <summary>R8: an arrangement in force, with the texts trimmed and the country upper case.</summary>
    public static RelianceArrangement Create(
        int tenantId,
        RelianceDirection direction,
        RelianceBasis basis,
        string? firmName,
        string? country,
        string? registration,
        DateOnly agreedOn,
        string? note,
        int createdByUserId,
        string createdByName,
        DateTimeOffset createdAt,
        Guid? publicId = null) =>
        throw new NotImplementedException();
}
