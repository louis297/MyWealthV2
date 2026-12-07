using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Reports.BankReconciliation;

/// <summary>The request side of the Bank Reconciliation Report: a client money account of the caller's Tenant.</summary>
public sealed class BankReconciliationReportRequests(IApplicationDbContext db) : IReportRequests
{
    public string Code => BankReconciliationBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = BankReconciliationBinder.Bind(parameters);
        await BankReconciliationBinder.EnsureScopeAsync(db, caller.TenantId, binding, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }
}
