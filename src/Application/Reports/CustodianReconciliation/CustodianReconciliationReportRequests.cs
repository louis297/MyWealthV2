using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The request and schedule side of the Custodian Reconciliation Report
/// (docs/features/custodian-reconciliation-report.md R2–R5, R7): a safekeeping account of the caller's Tenant, and a
/// run of it when one is named.
/// </summary>
public sealed class CustodianReconciliationReportRequests(IApplicationDbContext db) : IScheduledReportRequests
{
    public string Code => CustodianReconciliationBinder.Code;

    public Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<string> BindScheduleAsync(
        JsonElement parameters, ReportSchedule? existing, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers) =>
        throw new NotImplementedException();

    public Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    private IApplicationDbContext Db => db;
}
