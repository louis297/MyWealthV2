using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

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
    private readonly IApplicationDbContext _db = db;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IReportRequestsRegistry _registry = registry;
    private readonly IReportScheduler _scheduler = scheduler;

    public Task<Guid> Handle(RetryReportExecutionCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
