using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.Tax.CustomerIncomeSummary;

/// <summary>The request side of the Tax Year Income Summary.</summary>
public sealed class CustomerIncomeSummaryReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public string Code => CustomerIncomeSummaryBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        // Income-summary R16, R19: the scope of a Customer report; the tax residency is not read.
        var binding = CustomerIncomeSummaryBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        return new ReportRequestBinding(binding.SnapshotJson);
    }
}
