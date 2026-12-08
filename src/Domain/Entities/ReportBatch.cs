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

    public static ReportBatch Queue(
        int tenantId,
        int reportId,
        string triggerKind,
        string parametersJson,
        int? triggeredByUserId,
        int? scheduleId = null)
    {
        throw new NotImplementedException();
    }

    public void MarkStarted(DateTimeOffset at)
    {
        throw new NotImplementedException();
    }

    public void FailStart(string message, DateTimeOffset at)
    {
        throw new NotImplementedException();
    }

    public void ClearStartFailure()
    {
        throw new NotImplementedException();
    }
}
