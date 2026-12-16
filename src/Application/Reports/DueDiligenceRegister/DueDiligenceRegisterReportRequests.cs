using System.Text.Json;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>
/// The request and schedule side of the Due Diligence Register (due-diligence-file-and-register R33 to R35). The policy of
/// the Tenant scope, checked by the pipeline, is the whole scope check: the register names no subject.
/// </summary>
public sealed class DueDiligenceRegisterReportRequests(TimeProvider time) : IScheduledReportRequests
{
    public string Code => DueDiligenceRegisterBinder.Code;

    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.FromResult(new ReportRequestBinding(
            DueDiligenceRegisterBinder.Bind(parameters, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime)).SnapshotJson));

    public Task<string> BindScheduleAsync(
        JsonElement parameters, ReportSchedule? existing, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.FromResult(DueDiligenceRegisterBinder.BindSchedule(parameters));

    // R35: the Tenant scope's policy is the whole scope check of an edit and of a disable.
    public Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    // R33; compliance-role R13: a schedule is visible to every holder of due-diligence.register in the Tenant, whom the
    // read of the schedules keeps to.
    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return caller.Role != UserRole.Customer;
    }

    // R35: the job gets the snapshot {}; the generator counts the year to the day before the run.
    public Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<ScheduledRun?>(new ScheduledRun(parameters.GetRawText()));
}
