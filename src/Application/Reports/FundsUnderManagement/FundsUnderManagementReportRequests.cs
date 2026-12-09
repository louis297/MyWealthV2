using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The request side of the Funds Under Management Report (docs/features/funds-under-management-report.md R23–R25): two
/// days by the platform's clock, and an ended valuation run of the Tenant through the last of them; and its schedule
/// side (R26): a schedule period, and a run with the days of the period. The policy of the Tenant scope, checked by the
/// pipeline, is the whole scope check: the report is always of the whole Tenant.
/// </summary>
public sealed class FundsUnderManagementReportRequests(IApplicationDbContext db, TimeProvider time) : IScheduledReportRequests
{
    public string Code => FundsUnderManagementBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var binding = FundsUnderManagementBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        await TenantValuation.EnsureValuedThroughAsync(db, caller.TenantId, binding.To, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }

    public Task<string> BindScheduleAsync(
        JsonElement parameters, ReportSchedule? existing, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.FromResult(FundsUnderManagementBinder.BindSchedule(parameters));

    // R26: as the Bank Reconciliation Report, the Tenant scope's policy is the whole scope check.
    public Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return caller.Role != UserRole.Customer;
    }

    // R26, report-schedule-period R4, R17: the days of the period before the day the job fires; the job checks them.
    public Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<ScheduledRun?>(new ScheduledRun(
            FundsUnderManagementBinder.RunSnapshot(parameters, LedgerDay.Of(time.GetUtcNow())).SnapshotJson));
}
