using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-disclosure R17: the record that a person of the firm gave one Customer disclosure on one day: some sections of one
/// version of the disclosure statement, the adviser statement of one Adviser, or both. Created whole and never changed. An
/// acknowledgement is added beside it once (R21), and a wrong line is withdrawn (R22). No domain event (R42).
/// </summary>
public class DisclosureLine : BaseAuditableEntity
{
    public const string AcknowledgedOnMessage =
        "AcknowledgedOn is required and must be a date from the day the disclosure was given to the day after the current UTC day.";

    public const string AcknowledgementMessage = "The disclosure line has an acknowledgement.";

    public const string WithdrawalNoteMessage = "Note is required and must be at most 1000 characters.";

    public const string WithdrawnMessage = "The disclosure line is withdrawn already.";

    private readonly List<DisclosureLineSection> _sections = [];

    private DisclosureLine()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public DateOnly GivenOn { get; private set; }

    public AdviceChannel Channel { get; private set; }

    /// <summary>R19: whether the information was given in writing.</summary>
    public bool InWriting { get; private set; }

    /// <summary>R19: whether the Customer was told that it is available in writing; null when it was given in writing.</summary>
    public bool? WrittenOffered { get; private set; }

    public int? StatementVersionId { get; private set; }

    /// <summary>The version of the firm's disclosure statement whose sections were given, or null.</summary>
    public DisclosureStatementVersion? StatementVersion { get; private set; }

    public int? AdviserStatementVersionId { get; private set; }

    /// <summary>The version of an Adviser's statement that was given, or null.</summary>
    public AdviserStatementVersion? AdviserStatementVersion { get; private set; }

    /// <summary>The name of the named Adviser as it was then.</summary>
    public string? AdviserName { get; private set; }

    public string? Note { get; private set; }

    public int RecordedByUserId { get; private set; }

    /// <summary>The name of the person as it was then.</summary>
    public string RecordedByName { get; private set; } = null!;

    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>R21: the day the Customer said they received it, as a person of the firm heard or read it.</summary>
    public DateOnly? AcknowledgedOn { get; private set; }

    public AdviceChannel? AcknowledgedChannel { get; private set; }

    public string? AcknowledgementNote { get; private set; }

    public int? AcknowledgedByUserId { get; private set; }

    public string? AcknowledgedByName { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public int? WithdrawnByUserId { get; private set; }

    public string? WithdrawnByName { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public string? WithdrawalNote { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The stored rows, in no order; a read takes <see cref="SectionsInOrder"/>.</summary>
    public IReadOnlyList<DisclosureLineSection> Sections => _sections;

    /// <summary>R17: a line that is not withdrawn is in force.</summary>
    public bool IsInForce => WithdrawnAt is null;

    /// <summary>R18, R19: the line whole. <paramref name="statement"/> and <paramref name="adviserStatement"/> are the versions
    /// the content names. What cannot be recorded throws a <see cref="DomainException"/>.</summary>
    public static DisclosureLine Record(
        User customer,
        DisclosureLineContent content,
        DisclosureStatementVersion? statement,
        AdviserStatementVersion? adviserStatement,
        string? adviserName,
        AdvicePerson by,
        DateTimeOffset at)
    {
        if (customer is not { Role: UserRole.Customer, TenantId: { } tenantId })
        {
            throw new DomainException("A disclosure line is of a Customer.");
        }

        if (content.Refusals(DisclosureDays.LatestTypedDay(at)).Concat(content.RefusalsAgainst(statement, adviserStatement))
                .FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        if ((statement?.TenantId ?? tenantId) != tenantId || (adviserStatement?.TenantId ?? tenantId) != tenantId)
        {
            throw new DomainException("A disclosure line names versions of the Tenant of the Customer.");
        }

        var line = new DisclosureLine
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customer.Id,
            GivenOn = content.GivenOn!.Value,
            Channel = content.Channel!.Value,
            InWriting = content.InWriting!.Value,
            WrittenOffered = content.WrittenOffered,
            StatementVersion = statement,
            AdviserStatementVersion = adviserStatement,
            AdviserName = adviserStatement is null ? null : adviserName,
            Note = DisclosureStatementContent.Normalise(content.Note),
            RecordedByUserId = by.Id,
            RecordedByName = by.Name,
            RecordedAt = at
        };
        line._sections.AddRange(content.Sections.Select(section => DisclosureLineSection.Create(tenantId, section!.Value)));
        return line;
    }

    /// <summary>R21, R22: why nothing can be added to the line, or null.</summary>
    public DisclosureRefusal? StatusRefusal() => IsInForce ? null : new DisclosureRefusal("Status", WithdrawnMessage);

    /// <summary>R21: why no acknowledgement of <paramref name="on"/> can be recorded, or null.</summary>
    public DisclosureRefusal? AcknowledgementRefusal(DateOnly on) =>
        StatusRefusal()
        ?? (AcknowledgedOn is not null ? new DisclosureRefusal("Acknowledgement", AcknowledgementMessage) : null)
        ?? (on < GivenOn ? new DisclosureRefusal(nameof(AcknowledgedOn), AcknowledgedOnMessage) : null);

    /// <summary>R21: adds that the Customer said they received it, once. A refusal throws a <see cref="DomainException"/>.</summary>
    public void Acknowledge(DateOnly on, AdviceChannel channel, string? note, AdvicePerson by, DateTimeOffset at)
    {
        if (AcknowledgementRefusal(on) is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        if (on > DisclosureDays.LatestTypedDay(at))
        {
            throw new DomainException(AcknowledgedOnMessage);
        }

        var trimmed = DisclosureStatementContent.Normalise(note);
        if (trimmed is { Length: > DisclosureLineContent.NoteMaxLength })
        {
            throw new DomainException(DisclosureLineContent.NoteMessage);
        }

        AcknowledgedOn = on;
        AcknowledgedChannel = channel;
        AcknowledgementNote = trimmed;
        AcknowledgedByUserId = by.Id;
        AcknowledgedByName = by.Name;
        AcknowledgedAt = at;
    }

    /// <summary>R22: marks the line as recorded by mistake. It keeps everything it holds.</summary>
    public void Withdraw(string? note, AdvicePerson by, DateTimeOffset at)
    {
        if (StatusRefusal() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        if (DisclosureStatementContent.Normalise(note) is not { Length: <= DisclosureLineContent.NoteMaxLength } trimmed)
        {
            throw new DomainException(WithdrawalNoteMessage);
        }

        WithdrawnByUserId = by.Id;
        WithdrawnByName = by.Name;
        WithdrawnAt = at;
        WithdrawalNote = trimmed;
    }

    /// <summary>The sections that were given, in the order of R6.</summary>
    public IReadOnlyList<DisclosureSection> SectionsInOrder() => _sections.Select(row => row.Section).Order().ToList();
}
