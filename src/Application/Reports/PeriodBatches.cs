using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports;

/// <summary>The batch of a report of a period (docs/features/report-batches.md R5 to R7), for each report whose batch names two
/// days.</summary>
public sealed class PeriodBatches(IApplicationDbContext db, BatchCustomers customers, TimeProvider time)
{
    /// <summary>R5: the parameters and the clock; R6: an ended valuation run of the Tenant through the last day of the batch.</summary>
    public async Task<string> BindAsync(JsonElement parameters, int tenantId, CancellationToken cancellationToken)
    {
        var binding = ReportBatchParameters.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        await TenantValuation.EnsureValuedThroughAsync(db, tenantId, binding.To, cancellationToken);
        return binding.SnapshotJson;
    }

    /// <summary>R7: the Customers of the days of the snapshot.</summary>
    public Task<IReadOnlyList<BatchCustomer>> CustomersAsync(
        int tenantId, int reportId, string batchSnapshotJson, CancellationToken cancellationToken)
    {
        var (from, to) = ReportBatchParameters.Days(batchSnapshotJson);
        return customers.ForAsync(tenantId, reportId, from, to, cancellationToken);
    }
}
