using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The request side of the Funds Under Management Report (docs/features/funds-under-management-report.md R23–R25): two
/// days by the platform's clock, and an ended valuation run of the Tenant through the last of them. The policy of the
/// Tenant scope, checked by the pipeline, is the whole scope check: the report is always of the whole Tenant.
/// </summary>
public sealed class FundsUnderManagementReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public string Code => FundsUnderManagementBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var binding = FundsUnderManagementBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        await TenantValuation.EnsureValuedThroughAsync(db, caller.TenantId, binding.To, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }
}
