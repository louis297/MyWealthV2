using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Reports;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// Trade-confirmation R6, R7: the one place an execution is made for a domain event. It names the Tenant itself, so that
/// a handler on the worker can call it.
/// </summary>
public sealed class ReportEventExecutions(IApplicationDbContext db, IReportScheduler scheduler)
{
    /// <summary>
    /// Stores and queues an execution of <paramref name="reportCode"/> for <paramref name="customerId"/> with
    /// <paramref name="eventKey"/> when the report is active, granted to the Tenant and allows the trigger
    /// <c>event</c>, and, when <paramref name="readChoice"/>, is turned on for the Customer (R28). When an execution with
    /// the key that is not Failed exists it stores nothing, and queues that execution's job again while it is Queued
    /// (R7). <paramref name="triggeredByUserId"/> is the person who asked for it, null for an event. Returns the execution
    /// stored, or null.
    /// </summary>
    public async Task<ReportExecution?> QueueAsync(
        int tenantId,
        string reportCode,
        int customerId,
        string snapshotJson,
        string eventKey,
        bool readChoice,
        int? triggeredByUserId,
        CancellationToken cancellationToken)
    {
        var report = await db.Reports.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Code == reportCode, cancellationToken);
        if (report is null || !report.IsActive
                           || !TenantReportGrantDto.ParseTriggers(report.AllowedTriggers).Contains("event", StringComparer.Ordinal))
        {
            return null;
        }

        var granted = await db.TenantReports.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == report.Id, cancellationToken);
        if (!granted)
        {
            return null;
        }

        if (readChoice)
        {
            var choice = await db.CustomerAutomaticReports.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.CustomerId == customerId && row.ReportId == report.Id)
                .Select(row => (bool?)row.Enabled)
                .SingleOrDefaultAsync(cancellationToken);
            if (!AutomaticReports.IsOn(choice))
            {
                return null;
            }
        }

        var live = await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ReportId == report.Id && row.EventKey == eventKey && row.Status != "Failed")
            .Select(row => new { row.PublicId, row.Status })
            .FirstOrDefaultAsync(cancellationToken);
        if (live is not null)
        {
            // R7: the first delivery may have stopped between storing the execution and queueing its job.
            if (live.Status == "Queued")
            {
                scheduler.Enqueue(live.PublicId);
            }

            return null;
        }

        var execution = ReportExecution.Queue(
            tenantId, report.Id, ReportTriggerKinds.Event, snapshotJson, triggeredByUserId, eventKey: eventKey);
        if (triggeredByUserId is null)
        {
            execution.CreatedBy = SystemActor.Name;
        }

        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync(cancellationToken);
        scheduler.Enqueue(execution.PublicId);
        return execution;
    }
}
