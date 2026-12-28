using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The request side of one catalog report (reports §7.1): it binds the <c>parameters</c> of a request on <c>webapi</c>
/// and checks the caller's scope, so that the shared pipeline never branches on a report code. Its
/// <see cref="IReportGenerator"/> makes the result on <c>worker</c>.
/// </summary>
public interface IReportRequests
{
    string Code { get; }

    /// <summary>
    /// Binds a manual request: a 400 on a parameter, a 404 out of the caller's scope. Returns the parameter snapshot
    /// stored on the execution and its <c>asOf</c>, if the report has one.
    /// </summary>
    Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken);
}

public sealed record ReportRequestBinding(string SnapshotJson, DateTimeOffset? AsOf = null);

/// <summary>
/// The schedule side of a report that can be scheduled (reports §7.1, step 6). A report without one cannot be
/// scheduled, whatever its catalog row allows.
/// </summary>
public interface IScheduledReportRequests : IReportRequests
{
    /// <summary>
    /// Binds the parameters of a schedule on create (<paramref name="existing"/> is null) or update, and checks the
    /// caller's scope. Returns the parameter snapshot stored on the schedule.
    /// </summary>
    Task<string> BindScheduleAsync(
        JsonElement parameters,
        ReportSchedule? existing,
        ReportCaller caller,
        CancellationToken cancellationToken);

    /// <summary>Checks that a stored schedule is inside the caller's scope before it is disabled; otherwise 404.</summary>
    Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the caller sees a stored schedule in the schedule list. <paramref name="customerAdvisers"/> maps a
    /// Customer's PublicId to the assigned Adviser's Person id.
    /// </summary>
    bool IsScheduleVisible(
        JsonElement parameters,
        ReportCaller caller,
        IReadOnlyDictionary<Guid, int?> customerAdvisers);

    /// <summary>
    /// When the recurring job fires: the run to queue, with the parameter snapshot its execution stores, or null when
    /// the subject of the stored parameters no longer exists in the Tenant. No caller: the run is the system's. A
    /// schedule with no schedule period gives its parameters as they are (report-schedule-period R2, R17).
    /// </summary>
    Task<ScheduledRun?> PrepareScheduledRunAsync(
        JsonElement parameters,
        int tenantId,
        CancellationToken cancellationToken);
}

/// <summary>
/// The batch side of a report (docs/features/report-batches.md R4, §7): a report that has one takes a report batch, which makes one
/// execution for each of its Customers.
/// </summary>
public interface IBatchReportRequests : IReportRequests
{
    /// <summary>R31, fund-tax-statements R18: whether the batch reads the choice of a Customer for automatic reports. A report that says no
    /// is made for each of its Customers, and nobody turns it on or off for one.</summary>
    bool ReadsChoice { get; }

    /// <summary>R5, R6: binds the parameters of a batch by hand and checks that the batch can be made now. Returns the snapshot the batch
    /// stores.</summary>
    Task<string> BindBatchAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken);

    /// <summary>R7: the Customers of a batch when it starts, in the order they were created.</summary>
    Task<IReadOnlyList<BatchCustomer>> BatchCustomersAsync(
        int tenantId, int reportId, string batchSnapshotJson, CancellationToken cancellationToken);

    /// <summary>R8: the snapshot of the execution of one Customer of a batch.</summary>
    string ExecutionSnapshot(string batchSnapshotJson, Guid customerId);
}

/// <summary>
/// The batch side of a report of a period (report-batches R4): its batch names two days, and the report also takes a schedule for every
/// Customer. The report item says <c>everyCustomer</c> for it. It reads no store to bind a schedule.
/// </summary>
public interface IPeriodBatchReportRequests : IBatchReportRequests, IScheduledReportRequests
{
    /// <summary>R18: the stored parameters of a schedule for every Customer.</summary>
    string BindBatchSchedule(JsonElement parameters);

    /// <summary>R21: the snapshot of the batch of a run of a schedule for every Customer on <paramref name="runDay"/>.</summary>
    string BatchRunSnapshot(JsonElement scheduleParameters, DateOnly runDay);
}

/// <summary>A run of a schedule: the parameter snapshot its execution stores, and its <c>asOf</c> if the report has one.</summary>
/// <summary>
/// Trade-confirmation R5: the event side of a report's request side. A report that the platform makes from a domain
/// event has one; its handlers store executions through <see cref="ReportEventExecutions"/>.
/// </summary>
public interface IEventReportRequests : IReportRequests
{
    /// <summary>Advice-document R8: whether a handler reads the choice of a Customer before it has the report made. A report
    /// that says no is made for every Customer, and nobody turns it on or off for one.</summary>
    bool ReadsChoice { get; }

    /// <summary>R27: the report's own check before a failed execution of an event is made again; throws a validation
    /// failure at <c>Status</c> to refuse it.</summary>
    Task EnsureCanRetryAsync(ReportExecution execution, CancellationToken cancellationToken);
}

public sealed record ScheduledRun(string SnapshotJson, DateTimeOffset? AsOf = null);

/// <summary>The signed-in caller of a report request, after the pipeline has checked the role and the Tenant.</summary>
public sealed record ReportCaller(ICurrentUser User, int TenantId, UserRole Role);

public interface IReportRequestsRegistry
{
    IReportRequests? Find(string code);

    IScheduledReportRequests? FindScheduled(string code);

    /// <summary>Report-batches R4: the batch side of a report, or null when the report takes no batch.</summary>
    IBatchReportRequests? FindBatch(string code);

    /// <summary>Report-batches R4, R18: the same for a report whose batch is of a period, or null.</summary>
    IPeriodBatchReportRequests? FindPeriodBatch(string code);

    IEventReportRequests? FindEvent(string code);

    /// <summary>Report-batches R31, trade-confirmation R28: a report has a choice per Customer when it has a
    /// batch side or an event side that reads the choice (advice-document R8, fund-tax-statements R18).</summary>
    bool HasAutomaticChoice(string code);
}

public sealed class ReportRequestsRegistry(IEnumerable<IReportRequests> requests) : IReportRequestsRegistry
{
    public IReportRequests? Find(string code) =>
        requests.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));

    public IScheduledReportRequests? FindScheduled(string code) => Find(code) as IScheduledReportRequests;

    public IBatchReportRequests? FindBatch(string code) => Find(code) as IBatchReportRequests;

    public IPeriodBatchReportRequests? FindPeriodBatch(string code) => Find(code) as IPeriodBatchReportRequests;

    public IEventReportRequests? FindEvent(string code) => Find(code) as IEventReportRequests;

    public bool HasAutomaticChoice(string code) =>
        FindBatch(code) is { ReadsChoice: true } || FindEvent(code) is { ReadsChoice: true };
}
