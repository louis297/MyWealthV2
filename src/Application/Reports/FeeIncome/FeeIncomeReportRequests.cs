using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The request side of the Fee Income Report (docs/features/fee-income-report.md R23–R25): two days by the platform's
/// clock, and an ended advisory fee run of the Tenant through the last of them; and its schedule side (R26): a schedule
/// period, and a run with the days of the period. The policy of the Tenant scope, checked by the pipeline, is the whole
/// scope check: the report is always of the whole Tenant.
/// </summary>
public sealed class FeeIncomeReportRequests(IApplicationDbContext db, TimeProvider time) : IScheduledReportRequests
{
    public string Code => FeeIncomeBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var binding = FeeIncomeBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        await TenantAdvisoryFee.EnsureAccruedThroughAsync(db, caller.TenantId, binding.To, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }

    public Task<string> BindScheduleAsync(
        JsonElement parameters, ReportSchedule? existing, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.FromResult(FeeIncomeBinder.BindSchedule(parameters));

    // R26: as the Funds Under Management Report, the Tenant scope's policy is the whole scope check.
    public Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return caller.Role != UserRole.Customer;
    }

    // R26, report-schedule-period R4, R17: the days of the period before the day the job fires; the job checks them (R27).
    public Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<ScheduledRun?>(new ScheduledRun(FeeIncomeBinder.RunSnapshot(parameters, LedgerDay.Of(time.GetUtcNow())).SnapshotJson));
}
