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

/// <summary>A run of a schedule: the parameter snapshot its execution stores, and its <c>asOf</c> if the report has one.</summary>
public sealed record ScheduledRun(string SnapshotJson, DateTimeOffset? AsOf = null);

/// <summary>The signed-in caller of a report request, after the pipeline has checked the role and the Tenant.</summary>
public sealed record ReportCaller(ICurrentUser User, int TenantId, UserRole Role);

public interface IReportRequestsRegistry
{
    IReportRequests? Find(string code);

    IScheduledReportRequests? FindScheduled(string code);
}

public sealed class ReportRequestsRegistry(IEnumerable<IReportRequests> requests) : IReportRequestsRegistry
{
    public IReportRequests? Find(string code) =>
        requests.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));

    public IScheduledReportRequests? FindScheduled(string code) => Find(code) as IScheduledReportRequests;
}
