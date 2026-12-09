using MyWealthV2.Domain.Reports;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// A report batch (docs/features/report-batches.md R3): one instruction that makes one Customer-scoped report for every
/// Customer it applies to. It keeps the report, the parameters without a Customer, the trigger and the person or the
/// schedule. Its Customers are fixed when it starts (R9); until then a start that failed keeps its message (R12).
/// </summary>
public class ReportBatch : BaseAuditableEntity
{
    private ReportBatch()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ReportId { get; private set; }

    public int? ScheduleId { get; private set; }

    public string TriggerKind { get; private set; } = string.Empty;

    public string ParametersJson { get; private set; } = string.Empty;

    public int? TriggeredByUserId { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? StartFailedAt { get; private set; }

    public string? StartError { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R3: a batch asked for by a person (<c>Manual</c>) or made by a schedule (<c>Scheduled</c>).</summary>
    public static ReportBatch Queue(
        int tenantId,
        int reportId,
        string triggerKind,
        string parametersJson,
        int? triggeredByUserId,
        int? scheduleId = null)
    {
        var matches = triggerKind switch
        {
            ReportTriggerKinds.Manual => triggeredByUserId is not null && scheduleId is null,
            ReportTriggerKinds.Scheduled => scheduleId is not null && triggeredByUserId is null,
            _ => false
        };
        if (!matches)
        {
            throw new ArgumentException(
                "A Manual batch names a person and no schedule; a Scheduled batch names a schedule and no person.",
                nameof(triggerKind));
        }

        return new ReportBatch
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            ReportId = reportId,
            ScheduleId = scheduleId,
            TriggerKind = triggerKind,
            ParametersJson = parametersJson,
            TriggeredByUserId = triggeredByUserId
        };
    }

    /// <summary>R9: the batch has started; its Customers are fixed. A batch starts once.</summary>
    public void MarkStarted(DateTimeOffset at)
    {
        if (StartedAt is not null)
        {
            throw new InvalidOperationException("The batch has started.");
        }

        StartedAt = at;
        StartFailedAt = null;
        StartError = null;
    }

    /// <summary>R12: the start failed and stored nothing; the batch keeps the message and the time.</summary>
    public void FailStart(string message, DateTimeOffset at)
    {
        if (StartedAt is not null)
        {
            throw new InvalidOperationException("The batch has started.");
        }

        var text = message ?? string.Empty;
        StartFailedAt = at;
        StartError = text.Length <= 2000 ? text : text[..2000];
    }

    /// <summary>R13: a retry of a batch whose start failed clears the failure, so that the job starts it again.</summary>
    public void ClearStartFailure()
    {
        StartFailedAt = null;
        StartError = null;
    }
}
