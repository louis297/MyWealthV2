using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The request and schedule side of the Custodian Reconciliation Report
/// (docs/features/custodian-reconciliation-report.md R2–R5, R7): a safekeeping account of the caller's Tenant, and a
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
                new ValidationFailure("safekeepingAccountId", CustodianReconciliationBinder.NoRunMessage)
            ]);
        }

        return new ReportRequestBinding(binding.SnapshotJson);
    }

    public Task<string> BindScheduleAsync(
        JsonElement parameters, ReportSchedule? existing, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task EnsureScheduleInScopeAsync(ReportSchedule schedule, ReportCaller caller, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public bool IsScheduleVisible(JsonElement parameters, ReportCaller caller, IReadOnlyDictionary<Guid, int?> customerAdvisers) =>
        throw new NotImplementedException();

    public Task<ScheduledRun?> PrepareScheduledRunAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
