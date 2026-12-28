using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;

namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>The request side of the Fund Update (docs/features/fund-update.md R31, R32): a fund of the Tenant, Open or Closed, and a quarter
/// end whose figures are ready. The policy of the Tenant scope, checked by the pipeline, says who may ask. No schedule, no batch and no
/// event.</summary>
public sealed class FundUpdateReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public string Code => FundUpdateBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var (managedFundId, quarterEnd) = FundUpdateBinder.Bind(parameters);
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                       .SingleOrDefaultAsync(row => row.TenantId == caller.TenantId && row.PublicId == managedFundId, cancellationToken)
                   ?? throw FundUpdateBinder.FundNotFound();
        var state = await FundUpdateState.ReadAsync(db, fund, cancellationToken);
        return FundUpdateBinder.Refusal(state, quarterEnd, UnitPricingSettingsRules.Today(time)) is { } refusal
            ? throw refusal
            : new ReportRequestBinding(FundUpdateBinder.Snapshot(managedFundId, quarterEnd));
    }
}
