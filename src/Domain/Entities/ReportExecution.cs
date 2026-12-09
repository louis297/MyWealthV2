using MyWealthV2.Domain.Reports;

namespace MyWealthV2.Domain.Entities;

public class ReportExecution : BaseAuditableEntity
{
    private ReportExecution()
    {
    }

    public Guid PublicId { get; private set; }

    public int ReportId { get; private set; }

    public int? ScheduleId { get; private set; }

    public int TenantId { get; private set; }

    public string TriggerKind { get; private set; } = string.Empty;

    public string Status { get; private set; } = string.Empty;

    public string ParametersJson { get; private set; } = string.Empty;

    public DateTimeOffset? AsOf { get; private set; }

    public int? TriggeredByUserId { get; private set; }

    public string? ResultStorageKey { get; private set; }

    public string? ErrorMessage { get; private set; }

    /// <summary>Report-batches R15: <c>Refused</c> or <c>Faulted</c> on a Failed execution; null on any other.</summary>
    public string? FailureKind { get; private set; }

    /// <summary>Trade-confirmation R7: the document an execution made for an event is; null on any other execution.</summary>
    public string? EventKey { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>
    /// Queues an execution. Trade-confirmation R8: an event key if and only if the trigger kind is
    /// <see cref="ReportTriggerKinds.Event"/>, of at most 100 characters (R7).
    /// </summary>
    public static ReportExecution Queue(
        int tenantId,
        int reportId,
        string triggerKind,
        string parametersJson,
        int? triggeredByUserId,
        DateTimeOffset? asOf = null,
        int? scheduleId = null,
        string? eventKey = null)
    {
        if (triggerKind == ReportTriggerKinds.Event)
        {
            if (string.IsNullOrEmpty(eventKey) || eventKey.Length > MaxEventKeyLength)
            {
                throw new ArgumentException(
                    $"An execution made for an event needs an event key of 1 to {MaxEventKeyLength} characters.", nameof(eventKey));
            }
        }
        else if (eventKey is not null)
        {
            throw new ArgumentException("Only an execution made for an event has an event key.", nameof(eventKey));
        }

        return new ReportExecution
        {
            PublicId = Guid.NewGuid(),
            TenantId = tenantId,
            ReportId = reportId,
            ScheduleId = scheduleId,
            TriggerKind = triggerKind,
            Status = "Queued",
            ParametersJson = parametersJson,
            AsOf = asOf,
            TriggeredByUserId = triggeredByUserId,
            EventKey = eventKey
        };
    }

    public const int MaxEventKeyLength = 100;

    public void MarkRunning()
    {
        if (Status is "Succeeded" or "Failed")
        {
            return;
        }

        Status = "Running";
        ErrorMessage = null;
        FailureKind = null;
    }

    public void Succeed(string resultStorageKey)
    {
        Status = "Succeeded";
        ResultStorageKey = resultStorageKey;
        ErrorMessage = null;
        FailureKind = null;
    }

    /// <summary>Report-batches R15: stores the message and the kind of the failure.</summary>
    public void Fail(string errorMessage, string failureKind)
    {
        if (failureKind is not (ReportFailureKinds.Refused or ReportFailureKinds.Faulted))
        {
            throw new ArgumentException($"Unknown failure kind '{failureKind}'.", nameof(failureKind));
        }

        Status = "Failed";
        ResultStorageKey = null;
        FailureKind = failureKind;
        var message = errorMessage ?? string.Empty;
        ErrorMessage = message.Length <= 2000 ? message : message[..2000];
    }
}
