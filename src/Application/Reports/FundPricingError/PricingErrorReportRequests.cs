using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>The request side of the Pricing Error Report (docs/features/fund-pricing-errors.md R39): a pricing error of the Tenant whose
/// outcome is at least proposed. The policy of the Tenant scope, checked by the pipeline, says who may ask. No schedule and no
/// batch.</summary>
public sealed class PricingErrorReportRequests(IApplicationDbContext db) : IReportRequests
{
    public string Code => PricingErrorReportBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(JsonElement parameters, ReportCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var id = PricingErrorReportBinder.Bind(parameters);
        var status = await db.PricingErrors.IgnoreQueryFilters()
            .Where(row => row.TenantId == caller.TenantId && row.PublicId == id)
            .Select(row => (PricingErrorStatus?)row.Status)
            .SingleOrDefaultAsync(cancellationToken);
        return status switch
        {
            null => throw PricingErrorReportBinder.Failure(PricingErrorReportBinder.Field, "The pricing error was not found."),
            PricingErrorStatus.Draft => throw PricingErrorReportBinder.Failure(
                PricingErrorReportBinder.Field, "A draft has no report. Propose its outcome first."),
            _ => new ReportRequestBinding(PricingErrorReportBinder.Snapshot(id))
        };
    }
}
