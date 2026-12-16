using System.Globalization;
using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Account-monitoring R4, R5, R8, R15, R21: a stored line that puts something a Customer did in front of a person of the
/// firm. The monitoring check raises an alert of one of five rules, with its subject (the fact), a fact key that a
/// Customer has once per rule for its life, the band of the Customer and the detail as it was found; a person raises one
/// by hand with a note. Never deleted: only its status and its closing change. No domain event (R38).
/// </summary>
public class MonitoringAlert : BaseAuditableEntity
{
    public const int FactKeyMaxLength = 100;

    public const int NameMaxLength = 200;

    public const int NoteMaxLength = 2000;

    public const string NoteMessage = "Note is required and must be at most 2000 characters.";

    public const string ClosedMessage = "The alert is closed.";

    private MonitoringAlert()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int CustomerId { get; private set; }

    /// <summary>R4: the Account of the subject, or the one a person named, or none.</summary>
    public int? AccountId { get; private set; }

    public MonitoringRule Rule { get; private set; }

    /// <summary>R5: the subject by its rule; none for an alert by hand.</summary>
    public string? FactKey { get; private set; }

    public AlertSubjectKind? SubjectKind { get; private set; }

    public int? SubjectTransactionId { get; private set; }

    public int? SubjectWithdrawalId { get; private set; }

    public int? SubjectInKindTransferId { get; private set; }

    /// <summary>R32: the band of the Customer when the check raised it; none for an alert by hand.</summary>
    public RiskBand? Band { get; private set; }

    /// <summary>R8: what the rule compared, as one JSON text, written once.</summary>
    public string? DetailJson { get; private set; }

    public DateTimeOffset RaisedAt { get; private set; }

    public int? RaisedByUserId { get; private set; }

    public string? RaisedByName { get; private set; }

    /// <summary>R15: what the person saw.</summary>
    public string? Note { get; private set; }

    public MonitoringAlertStatus Status { get; private set; }

    public AlertOutcome? Outcome { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public int? ClosedByUserId { get; private set; }

    public string? ClosedByName { get; private set; }

    public string? ClosingNote { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>The subject kind each rule the check writes is about.</summary>
    public static AlertSubjectKind SubjectKindOf(MonitoringRule rule) => rule switch
    {
        MonitoringRule.PayerName or MonitoringRule.ExpectedDeposits => AlertSubjectKind.Transaction,
        MonitoringRule.InAndOut or MonitoringRule.NewPayee => AlertSubjectKind.Withdrawal,
        MonitoringRule.OwnerChange => AlertSubjectKind.InKindTransfer,
        _ => throw new DomainException("An alert by hand has no subject.")
    };

    /// <summary>The text trimmed when it is 1 to 2000 characters, else null.</summary>
    public static string? Text(string? text) =>
        text?.Trim() is { Length: > 0 and <= NoteMaxLength } trimmed ? trimmed : null;

    /// <summary>R15: an alert a person raises, with the Customer, an optional Account and a note.</summary>
    public static MonitoringAlert RaiseByPerson(
        int tenantId, int customerId, int? accountId, DueDiligenceActor by, string? note, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(by);
        return new MonitoringAlert
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            AccountId = accountId,
            Rule = MonitoringRule.RaisedByPerson,
            RaisedAt = at,
            RaisedByUserId = by.UserId,
            RaisedByName = by.Name,
            Note = Text(note) ?? throw new DomainException(NoteMessage),
            Status = MonitoringAlertStatus.Open
        };
    }

    /// <summary>R5, R8, R10 to R14: an alert the check writes for one fact of <paramref name="rule"/>. The fact key is
    /// the id of the subject, whose kind the rule gives.</summary>
    public static MonitoringAlert Raise(
        int tenantId,
        int customerId,
        int accountId,
        MonitoringRule rule,
        int subjectId,
        RiskBand band,
        string detailJson,
        DateTimeOffset at)
    {
        var kind = SubjectKindOf(rule);
        if (string.IsNullOrWhiteSpace(detailJson))
        {
            throw new DomainException("An alert of a rule keeps its detail.");
        }

        return new MonitoringAlert
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            CustomerId = customerId,
            AccountId = accountId,
            Rule = rule,
            FactKey = FactKeyOf(subjectId),
            SubjectKind = kind,
            SubjectTransactionId = kind == AlertSubjectKind.Transaction ? subjectId : null,
            SubjectWithdrawalId = kind == AlertSubjectKind.Withdrawal ? subjectId : null,
            SubjectInKindTransferId = kind == AlertSubjectKind.InKindTransfer ? subjectId : null,
            Band = band,
            DetailJson = detailJson,
            RaisedAt = at,
            Status = MonitoringAlertStatus.Open
        };
    }

    /// <summary>R21: closes the alert with an outcome and a note, by one person. A closed alert is not closed again.</summary>
    public void Close(AlertOutcome outcome, string? note, DueDiligenceActor by, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(by);
        if (Status != MonitoringAlertStatus.Open)
        {
            throw new DomainException(ClosedMessage);
        }

        if (!Enum.IsDefined(outcome))
        {
            throw new DomainException("An alert is closed as Explained or Unexplained.");
        }

        ClosingNote = Text(note) ?? throw new DomainException(NoteMessage);
        Outcome = outcome;
        ClosedByUserId = by.UserId;
        ClosedByName = by.Name;
        ClosedAt = at;
        Status = MonitoringAlertStatus.Closed;
    }

    /// <summary>R5: the fact key of a subject.</summary>
    public static string FactKeyOf(int subjectId) => subjectId.ToString(CultureInfo.InvariantCulture);

    /// <summary>The id of the subject, whatever its kind.</summary>
    public int? SubjectId => SubjectTransactionId ?? SubjectWithdrawalId ?? SubjectInKindTransferId;
}
