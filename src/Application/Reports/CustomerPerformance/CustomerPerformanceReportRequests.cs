using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerPerformance;

/// <summary>The request side of the Performance Report.</summary>
public sealed class CustomerPerformanceReportRequests(
    IApplicationDbContext db,
    TimeProvider time,
    ICustomerPerformance performance) : IReportRequests
{
    public string Code => CustomerPerformanceBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        // Performance-report R7, R11: the scope of a Customer report, then the period checked against the Customer
        // as the read would check it, so that a refusal is a message at the form and not a Failed execution.
        var binding = CustomerPerformanceBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        var period = await performance.PeriodAsync(customer, binding.From, binding.To, cancellationToken);
        CustomerPerformanceBinder.EnsurePeriod(period);
        return new ReportRequestBinding(binding.SnapshotJson);
    }
}
