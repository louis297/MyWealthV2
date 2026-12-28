using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundTaxReturn;

/// <summary>The request side of the Fund Tax Return Report (docs/features/fund-tax-statements.md R40): a fund of the Tenant and a tax year
/// in which one of its quarters is applied. The policy of the Tenant scope, checked by the pipeline, says who may ask. No schedule and no
/// batch.</summary>
public sealed class FundTaxReturnReportRequests(IApplicationDbContext db) : IReportRequests
{
    public string Code => FundTaxReturnBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var (managedFundId, taxYear) = FundTaxReturnBinder.Bind(parameters);
        var fundId = await db.ManagedFunds.IgnoreQueryFilters()
                         .Where(row => row.TenantId == caller.TenantId && row.PublicId == managedFundId)
                         .Select(row => (int?)row.Id)
                         .SingleOrDefaultAsync(cancellationToken)
                     ?? throw FundTaxReturnBinder.FundNotFound();
        var applied = await db.FundTaxQuarters.IgnoreQueryFilters().AnyAsync(
            row => row.TenantId == caller.TenantId && row.ManagedFundId == fundId && row.TaxYear == taxYear
                   && row.Status == FundTaxQuarterStatus.Applied,
            cancellationToken);
        return applied
            ? new ReportRequestBinding(FundTaxReturnBinder.Snapshot(managedFundId, taxYear))
            : throw FundTaxReturnBinder.NothingApplied(taxYear);
    }
}
