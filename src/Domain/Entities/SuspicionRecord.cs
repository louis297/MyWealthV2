using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Account-monitoring R25 to R29: the firm's own note that a person of the firm formed a suspicion about what a Customer
/// did or asked for, and of what the firm decided: <c>Reported</c> with the day and the reference the firm types in, or
/// <c>NotReported</c> with a note. It names alerts of its own Customer, or none. Decided once by one person and never
/// changed after; never deleted. It is not a report and changes nothing else (R27, R29). No domain event (R38).
/// </summary>
public class SuspicionRecord : BaseAuditableEntity
{
    public const int GroundsMaxLength = 4000;
    public const int ReferenceMaxLength = 100;
    public const int NoteMaxLength = 4000;
    public const int NameMaxLength = 200;
    public const int AlertsMax = 50;

    public static readonly DateOnly EarliestDay = new(1900, 1, 1);

    public const string FormedOnMessage = "FormedOn must be a day from 1900-01-01 to the day after the current day.";
    public const string GroundsMessage = "Grounds is required and must be at most 4000 characters.";
    public const string AlertsMessage = "Alerts must name at most 50 alerts of the customer, without a repeat.";
    public const string DecisionMessage = "Decision must be Reported or NotReported.";
    public const string ReportedOnMessage =
        "ReportedOn must be a day from the day the suspicion was formed to the day after the current day for Reported, and null for NotReported.";
    public const string ReferenceMessage = "Reference must be 1 to 100 characters for Reported, and null for NotReported.";
    public const string NoteMessage = "Note must be 1 to 4000 characters, and is required for NotReported.";

    private readonly List<SuspicionRecordAlert> _alerts = [];

    private SuspicionRecord()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int CustomerId { get; private set; }

    /// <summary>R25: the day the suspicion was formed.</summary>
    public DateOnly FormedOn { get; private set; }

    public string Grounds { get; private set; } = string.Empty;

    public int OpenedByUserId { get; private set; }

    public string OpenedByName { get; private set; } = string.Empty;

    public DateTimeOffset OpenedAt { get; private set; }

    public SuspicionStatus Status { get; private set; }

    public int? DecidedByUserId { get; private set; }

    public string? DecidedByName { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public DateOnly? ReportedOn { get; private set; }

    public string? Reference { get; private set; }

    public string? DecisionNote { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R25: the alerts the record names.</summary>
    public IReadOnlyList<SuspicionRecordAlert> Alerts => _alerts;

    /// <summary>The text trimmed when it is 1 to <paramref name="maxLength"/> characters, else null.</summary>
    public static string? Text(string? text, int maxLength) =>
        text?.Trim() is { Length: > 0 } trimmed && trimmed.Length <= maxLength ? trimmed : null;

    /// <summary>R25: opens a record of a suspicion formed on <paramref name="formedOn"/>, which is from 1900-01-01 to
    /// <paramref name="latestDay"/>, the day after the current UTC day. <paramref name="alertIds"/> are alerts of the
    /// Customer, which the caller has checked.</summary>
    public static SuspicionRecord Open(
        int tenantId,
        int customerId,
        DateOnly formedOn,
        string? grounds,
        IReadOnlyCollection<int> alertIds,
        DueDiligenceActor by,
        DateTimeOffset at,
        DateOnly latestDay)
    {
        ArgumentNullException.ThrowIfNull(by);
        ArgumentNullException.ThrowIfNull(alertIds);
        if (formedOn < EarliestDay || formedOn > latestDay)
        {
            throw new SuspicionRecordRefusal("FormedOn", FormedOnMessage);
        }

        var text = Text(grounds, GroundsMaxLength) ?? throw new SuspicionRecordRefusal("Grounds", GroundsMessage);
        if (alertIds.Count > AlertsMax || alertIds.Distinct().Count() != alertIds.Count)
        {
            throw new SuspicionRecordRefusal("Alerts", AlertsMessage);
        }

        var record = new SuspicionRecord
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            FormedOn = formedOn,
            Grounds = text,
            OpenedByUserId = by.UserId,
            OpenedByName = by.Name,
            OpenedAt = at,
            Status = SuspicionStatus.Open
        };
        record._alerts.AddRange(alertIds.Select(alertId => SuspicionRecordAlert.Create(tenantId, alertId)));
        return record;
    }

    /// <summary>R26: the decision, by one person, while the record is <c>Open</c>. <c>Reported</c> takes the day of the
    /// report, from <see cref="FormedOn"/> to <paramref name="latestDay"/>, and the reference, and an optional note;
    /// <c>NotReported</c> takes a note and neither of the two.</summary>
    public void Decide(
        SuspicionStatus decision,
        DateOnly? reportedOn,
        string? reference,
        string? note,
        DueDiligenceActor by,
        DateTimeOffset at,
        DateOnly latestDay)
    {
        ArgumentNullException.ThrowIfNull(by);
        if (Status != SuspicionStatus.Open)
        {
            throw new SuspicionRecordRefusal("Status", $"The suspicion record is {Status} and cannot be decided.");
        }

        string? cleanNote = null;
        if (note is not null)
        {
            cleanNote = Text(note, NoteMaxLength) ?? throw new SuspicionRecordRefusal("Note", NoteMessage);
        }

        switch (decision)
        {
            case SuspicionStatus.Reported:
                if (reportedOn is not { } day || day < FormedOn || day > latestDay)
                {
                    throw new SuspicionRecordRefusal("ReportedOn", ReportedOnMessage);
                }

                Reference = Text(reference, ReferenceMaxLength) ?? throw new SuspicionRecordRefusal("Reference", ReferenceMessage);
                ReportedOn = day;
                break;
            case SuspicionStatus.NotReported:
                if (reportedOn is not null)
                {
                    throw new SuspicionRecordRefusal("ReportedOn", ReportedOnMessage);
                }

                if (reference is not null)
                {
                    throw new SuspicionRecordRefusal("Reference", ReferenceMessage);
                }

                if (cleanNote is null)
                {
                    throw new SuspicionRecordRefusal("Note", NoteMessage);
                }

                break;
            default:
                throw new SuspicionRecordRefusal("Decision", DecisionMessage);
        }

        DecisionNote = cleanNote;
        DecidedByUserId = by.UserId;
        DecidedByName = by.Name;
        DecidedAt = at;
        Status = decision;
    }
}

/// <summary>Account-monitoring R25: an alert a suspicion record names.</summary>
public class SuspicionRecordAlert
{
    private SuspicionRecordAlert()
    {
    }

    public int SuspicionRecordId { get; private set; }

    public int AlertId { get; private set; }

    public int TenantId { get; private set; }

    internal static SuspicionRecordAlert Create(int tenantId, int alertId) => new() { TenantId = tenantId, AlertId = alertId };
}
