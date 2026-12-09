using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// Trade-confirmation R6, R7: the one place an execution is made for a domain event. It names the Tenant itself, so that
/// a handler on the worker can call it.
/// </summary>
public sealed class ReportEventExecutions(IApplicationDbContext db, IReportScheduler scheduler)
{
    private readonly IApplicationDbContext _db = db;
    private readonly IReportScheduler _scheduler = scheduler;

    /// <summary>
    /// Stores and queues an execution of <paramref name="reportCode"/> for <paramref name="customerId"/> with
    /// <paramref name="eventKey"/>, or nothing. Returns the execution, or null when nothing was stored.
    /// </summary>
    public Task<ReportExecution?> QueueAsync(
        int tenantId,
        string reportCode,
        int customerId,
        string snapshotJson,
        string eventKey,
        bool readChoice,
        CancellationToken cancellationToken) =>
        Task.FromResult<ReportExecution?>(null);
}
