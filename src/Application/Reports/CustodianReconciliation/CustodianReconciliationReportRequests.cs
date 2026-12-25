using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The request and schedule side of the Custodian Reconciliation Report
/// (docs/features/custodian-reconciliation-report.md R2–R5, R7): a safekeeping account, or a fund safekeeping account, of the caller's Tenant, and a
/// run of it when one is named. The policy of the Tenant scope, checked by the pipeline, is the whole scope check of a
/// schedule.
/// </summary>
public sealed class CustodianReconciliationReportRequests(IApplicationDbContext db) : IScheduledReportRequests
{
    public string Code => CustodianReconciliationBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var binding = CustodianReconciliationBinder.Bind(parameters);
        var account = await CustodianReconciliationBinder.EnsureScopeAsync(db, caller.TenantId, binding, cancellationToken);

        // R7: the newest run of an account with none cannot be printed.
        if (binding.ReconciliationId is null
            && !await db.CustodianReconciliations.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(row => row.TenantId == caller.TenantId && row.SafekeepingAccountId == account.Id, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(binding.AccountField, CustodianReconciliationBinder.NoRunMessage)
            ]);
        }

        return new ReportRequestBinding(binding.SnapshotJson);
    }

    // R5: a schedule names an account of the Tenant and no run; it is not checked for a run (R7).
    public async Task<string> BindScheduleAsync(
        JsonElement parameters, ReportSchedule? existing, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var binding = CustodianReconciliationBinder.BindSchedule(parameters);
        await CustodianReconciliationBinder.EnsureScopeAsync(db, caller.TenantId, binding, cancellationToken);
        return binding.SnapshotJson;
    }

    // R5: the Tenant scope's policy is the whole scope check of an edit and of a disable.
    public Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    // R5: a schedule is visible to every TenantAdmin of the Tenant.
    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return caller.Role != UserRole.Customer;
    }

    // R5: the job gets the snapshot of the schedule as it is; the generator checks its scope and its run (R7, R8).
    public Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<ScheduledRun?>(new ScheduledRun(parameters.GetRawText()));
}
