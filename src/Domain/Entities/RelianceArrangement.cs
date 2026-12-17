using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Instruments;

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

    public RelianceArrangementStatus Status => InForce ? RelianceArrangementStatus.InForce : RelianceArrangementStatus.Ended;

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
        DateOnly today)
    {
        var refusals = new List<DueDiligenceRefusal>();
        if (direction == RelianceDirection.Outward && basis == RelianceBasis.OverseasEquivalent)
        {
            refusals.Add(new(nameof(Basis), OutwardOverseasMessage));
        }

        if (Text(firmName, FirmNameMaxLength) is null)
        {
            refusals.Add(new(nameof(FirmName), FirmNameMessage));
        }

        if (CountryOf(country) is not { } code)
        {
            refusals.Add(new(nameof(Country), CountryMessage));
        }
        else if (basis == RelianceBasis.OverseasEquivalent && direction == RelianceDirection.Inward
                 && code == Countries.NewZealand)
        {
            refusals.Add(new(nameof(Country), OverseasNewZealandMessage));
        }

        if (registration is not null && Text(registration, RegistrationMaxLength) is null)
        {
            refusals.Add(new(nameof(Registration), RegistrationMessage));
        }

        if (agreedOn is not { } day || day < EarliestDay || day > today.AddDays(1))
        {
            refusals.Add(new(nameof(AgreedOn), AgreedOnMessage));
        }

        if ((note is null && direction == RelianceDirection.Inward)
            || (note is not null && Text(note, NoteMaxLength) is null))
        {
            refusals.Add(new(nameof(Note), NoteMessage));
        }

        return refusals;
    }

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
        Guid? publicId = null)
    {
        Refuse(RefusalsOf(direction, basis, firmName, country, registration, agreedOn, note, Today(createdAt)));
        return new RelianceArrangement
        {
            PublicId = publicId ?? Guid.NewGuid(),
            TenantId = tenantId,
            Direction = direction,
            Basis = basis,
            FirmName = Text(firmName, FirmNameMaxLength)!,
            Country = CountryOf(country)!,
            Registration = Text(registration, RegistrationMaxLength),
            AgreedOn = agreedOn,
            Note = Text(note, NoteMaxLength),
            CreatedByUserId = createdByUserId,
            CreatedByName = createdByName,
            CreatedAt = createdAt
        };
    }

    /// <summary>R9: the five fields of the other firm, by the rules of R8 for its direction and its basis, while it is in
    /// force. The direction and the basis do not change.</summary>
    public IReadOnlyList<DueDiligenceRefusal> ChangeRefusalsOf(
        string? firmName, string? country, string? registration, DateOnly? agreedOn, string? note, DateOnly today) =>
        InForce
            ? RefusalsOf(Direction, Basis, firmName, country, registration, agreedOn, note, today)
            : [new("Status", EndedMessage)];

    /// <summary>R9: replaces the five fields, trimmed, of an arrangement in force.</summary>
    public void Change(
        string? firmName, string? country, string? registration, DateOnly agreedOn, string? note, DateOnly today)
    {
        Refuse(ChangeRefusalsOf(firmName, country, registration, agreedOn, note, today));
        FirmName = Text(firmName, FirmNameMaxLength)!;
        Country = CountryOf(country)!;
        Registration = Text(registration, RegistrationMaxLength);
        AgreedOn = agreedOn;
        Note = Text(note, NoteMaxLength);
    }

    /// <summary>R10: what an end on <paramref name="endedOn"/> with <paramref name="note"/> breaks.</summary>
    public IReadOnlyList<DueDiligenceRefusal> EndRefusalsOf(DateOnly? endedOn, string? note, DateOnly today)
    {
        if (!InForce)
        {
            return [new("Status", EndedMessage)];
        }

        var refusals = new List<DueDiligenceRefusal>();
        if (endedOn is not { } day || day < AgreedOn || day > today.AddDays(1))
        {
            refusals.Add(new(nameof(EndedOn), EndedOnMessage));
        }

        if (Text(note, EndNoteMaxLength) is null)
        {
            refusals.Add(new(nameof(Note), EndNoteMessage));
        }

        return refusals;
    }

    /// <summary>R10: ends an arrangement in force, with the day, who with the name as it is, when and the note trimmed.
    /// An end is not undone.</summary>
    public void End(DateOnly endedOn, int endedByUserId, string endedByName, DateTimeOffset endedAt, string? note)
    {
        Refuse(EndRefusalsOf(endedOn, note, Today(endedAt)));
        EndedOn = endedOn;
        EndedByUserId = endedByUserId;
        EndedByName = endedByName;
        EndedAt = endedAt;
        EndNote = Text(note, EndNoteMaxLength);
    }

    /// <summary>The text trimmed when it is 1 to <paramref name="maxLength"/> characters, else null.</summary>
    public static string? Text(string? text, int maxLength) =>
        text?.Trim() is { Length: > 0 } trimmed && trimmed.Length <= maxLength ? trimmed : null;

    /// <summary>R8: a code of <see cref="Countries"/>, upper case, or null.</summary>
    public static string? CountryOf(string? country) =>
        country?.ToUpperInvariant() is { Length: 2 } code && Countries.All.Any(row => row.Code == code) ? code : null;

    private static DateOnly Today(DateTimeOffset at) => DateOnly.FromDateTime(at.UtcDateTime);

    private static void Refuse(IReadOnlyList<DueDiligenceRefusal> refusals)
    {
        if (refusals.Count > 0)
        {
            throw new DomainException(refusals[0].Message);
        }
    }
}
