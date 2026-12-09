using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Reports;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Commands.RetryReportBatch;

/// <summary>Report-batches R13: a TenantAdmin has the failed reports of a batch made again, or its start tried again.</summary>
[Authorize(Policy = Policies.ReportsTenantCreate)]
public record RetryReportBatchCommand(Guid Id) : IRequest;

public class RetryReportBatchCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportScheduler scheduler)
    : IRequestHandler<RetryReportBatchCommand>
{
    public async Task Handle(RetryReportBatchCommand request, CancellationToken cancellationToken)
    {
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var personId = currentUser.Person?.Id ?? throw new ForbiddenAccessException();
        var batch = await db.ReportBatches
                        .SingleOrDefaultAsync(row => row.PublicId == request.Id && row.TenantId == tenantId, cancellationToken)
                    ?? throw new NotFoundException("ReportBatch", request.Id);

        var items = await (
            from item in db.ReportBatchItems
            join execution in db.ReportExecutions on item.ExecutionId equals execution.Id
            where item.BatchId == batch.Id && item.TenantId == tenantId
            select new { Item = item, Execution = execution }).ToListAsync(cancellationToken);
        var counts = ReportBatchCounts.Of(items.Select(row => row.Execution.Status));
        var status = ReportBatchStatuses.Of(batch.StartedAt is not null, batch.StartFailedAt is not null, counts);

        switch (status)
        {
            case ReportBatchStatus.Queued or ReportBatchStatus.Running:
                throw Refused("The batch is still running.");
            case ReportBatchStatus.Completed:
                throw Refused("No report of this batch failed.");
        }

        var report = await db.Reports.AsNoTracking().SingleAsync(row => row.Id == batch.ReportId, cancellationToken);
        var granted = await db.TenantReports.AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == report.Id, cancellationToken);
        if (!report.IsActive || !granted)
        {
            throw Refused("The report of this batch is no longer available.");
        }

        if (status == ReportBatchStatus.Failed)
        {
            // R12: the job starts the batch again.
            batch.ClearStartFailure();
        }
        else
        {
            // The failed execution is not changed; the item names a new one with the same snapshot.
            foreach (var row in items.Where(row => row.Execution.Status == "Failed"))
            {
                var retry = ReportExecution.Queue(
                    tenantId, batch.ReportId, ReportTriggerKinds.Manual, row.Execution.ParametersJson, personId, row.Execution.AsOf);
                db.ReportExecutions.Add(retry);
                row.Item.Replace(retry);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        scheduler.EnqueueBatch(batch.PublicId);
    }

    private static ValidationException Refused(string message) => new([new ValidationFailure("Status", message)]);
}
