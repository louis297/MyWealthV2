using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Reports;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Commands.RetryReportExecution;

/// <summary>
/// Trade-confirmation R27: a TenantAdmin has a failed execution of a report made by an event made again. A new execution
/// with the same snapshot and event key, the trigger kind <c>Event</c> and the caller as the person who triggered it.
/// </summary>
[Authorize(Policy = Policies.ReportsTenantCreate)]
public record RetryReportExecutionCommand(Guid Id) : IRequest<Guid>;

public class RetryReportExecutionCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportRequestsRegistry registry,
    IReportScheduler scheduler)
    : IRequestHandler<RetryReportExecutionCommand, Guid>
{
    public async Task<Guid> Handle(RetryReportExecutionCommand request, CancellationToken cancellationToken)
    {
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var personId = currentUser.Person?.Id ?? throw new ForbiddenAccessException();
        var failed = await db.ReportExecutions.AsNoTracking()
                         .SingleOrDefaultAsync(row => row.PublicId == request.Id && row.TenantId == tenantId, cancellationToken)
                     ?? throw new NotFoundException("ReportExecution", request.Id);

        if (failed.EventKey is not { } eventKey)
        {
            throw Refused("Only a report made by an event is made again here.");
        }

        if (failed.Status != "Failed")
        {
            throw Refused("This report did not fail.");
        }

        var madeAgain = await db.ReportExecutions.AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == failed.ReportId && row.EventKey == eventKey
                             && row.Status != "Failed", cancellationToken);
        if (madeAgain)
        {
            throw Refused("This report was made again already.");
        }

        var report = await db.Reports.AsNoTracking().SingleAsync(row => row.Id == failed.ReportId, cancellationToken);
        var granted = await db.TenantReports.AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == report.Id, cancellationToken);
        var requests = registry.FindEvent(report.Code);
        if (!report.IsActive || !granted || requests is null)
        {
            throw Refused("The report is no longer available.");
        }

        // The report's own check, for example a confirmation whose trade the broker cancelled.
        await requests.EnsureCanRetryAsync(failed, cancellationToken);

        // The failed execution is not changed; the new one names the person who asked for it.
        var retry = ReportExecution.Queue(
            tenantId, failed.ReportId, ReportTriggerKinds.Event, failed.ParametersJson, personId, failed.AsOf, eventKey: eventKey);
        db.ReportExecutions.Add(retry);
        await db.SaveChangesAsync(cancellationToken);
        scheduler.Enqueue(retry.PublicId);
        return retry.PublicId;
    }

    private static ValidationException Refused(string message) => new([new ValidationFailure("Status", message)]);
}
