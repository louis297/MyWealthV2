using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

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
    public async Task RunAsync(Guid batchId)
    {
        var batch = await db.ReportBatches.SingleOrDefaultAsync(row => row.PublicId == batchId);
        if (batch is null)
        {
            return;
        }

        tenantIds.Engage(batch.TenantId);

        if (batch.StartedAt is null)
        {
            // R12: a batch whose start failed waits for a retry (R13).
            if (batch.StartFailedAt is not null)
            {
                return;
            }

            try
            {
                await StartAsync(batch);
            }
            catch (Exception exception)
            {
                await FailStartAsync(batch.TenantId, batchId, exception);
                return;
            }
        }

        // R10: the executions still to make, in the order the Customers were created. One that was left Running when
        // the worker stopped is made again.
        var pending = await (
            from item in db.ReportBatchItems.AsNoTracking()
            join execution in db.ReportExecutions.AsNoTracking() on item.ExecutionId equals execution.Id
            join customer in db.Users.AsNoTracking() on item.CustomerId equals customer.Id
            where item.BatchId == batch.Id && (execution.Status == "Queued" || execution.Status == "Running")
            orderby customer.Created, customer.Id
            select execution.PublicId).ToListAsync();

        foreach (var executionId in pending)
        {
            // A failure of one execution is stored on it and does not stop the job.
            await reports.Execute(executionId);
        }
    }

    /// <summary>R8, R9: one execution and one item per Customer of the batch, and its start time, in one save.</summary>
    private async Task StartAsync(ReportBatch batch)
    {
        var report = await db.Reports.AsNoTracking().SingleAsync(row => row.Id == batch.ReportId);
        var requests = registry.FindBatch(report.Code)
                       ?? throw new InvalidOperationException($"The report {report.Code} takes no batch.");
        var (from, to) = Days(batch.ParametersJson);

        foreach (var customer in await customers.ForAsync(batch.TenantId, batch.ReportId, from, to, CancellationToken.None))
        {
            var execution = ReportExecution.Queue(
                batch.TenantId,
                batch.ReportId,
                batch.TriggerKind,
                requests.ExecutionSnapshot(batch.ParametersJson, customer.PublicId),
                batch.TriggeredByUserId,
                asOf: null,
                batch.ScheduleId);
            execution.CreatedBy = "system";
            db.ReportExecutions.Add(execution);
            db.ReportBatchItems.Add(ReportBatchItem.Create(batch.TenantId, batch.Id, customer.Id, execution));
        }

        batch.MarkStarted(time.GetUtcNow());
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>R12: nothing of the start is stored; the batch keeps the message and the time, saved in a scope of its
    /// own, since the start's unsaved rows are still tracked here.</summary>
    private async Task FailStartAsync(int tenantId, Guid batchId, Exception exception)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITenantIdAccessor>().Engage(tenantId);
        var store = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var batch = await store.ReportBatches.SingleAsync(row => row.PublicId == batchId);
        if (batch.StartedAt is not null)
        {
            return;
        }

        batch.FailStart(exception.Message, time.GetUtcNow());
        await store.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>The two days of the snapshot of a batch, <c>{ from, to }</c> (R5).</summary>
    private static (DateOnly From, DateOnly To) Days(string parametersJson)
    {
        using var document = JsonDocument.Parse(parametersJson);
        DateOnly Day(string name) => DateOnly.ParseExact(
            document.RootElement.GetProperty(name).GetString() ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return (Day("from"), Day("to"));
    }
}
