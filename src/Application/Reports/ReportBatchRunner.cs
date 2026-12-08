using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The work of the job of a report batch (docs/features/report-batches.md R8–R10, R12): the start, once, then the
/// executions of its items one after another, each generated as <see cref="ReportJob.Execute"/> generates the execution
/// of a request.
/// </summary>
public sealed class ReportBatchRunner(
    IApplicationDbContext db,
    BatchCustomers customers,
    IReportRequestsRegistry registry,
    ReportJob reports,
    ITenantIdAccessor tenantIds,
    TimeProvider time,
    IServiceScopeFactory scopes)
{
    public Task RunAsync(Guid batchId)
    {
        _ = (db, customers, registry, reports, tenantIds, time, scopes);
        throw new NotImplementedException();
    }
}
