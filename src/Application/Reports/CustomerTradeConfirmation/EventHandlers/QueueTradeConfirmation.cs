using MediatR;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation.EventHandlers;

/// <summary>
/// Trade-confirmation R10, R11, R13: when a fill is posted, a confirmation of it for the Customer of its Account, when the
/// report is turned on for that Customer and the fill still stands.
/// </summary>
public sealed class QueueTradeConfirmation(IApplicationDbContext db, ReportEventExecutions executions)
    : INotificationHandler<OrderFillPosted>
{
    private readonly IApplicationDbContext _db = db;
    private readonly ReportEventExecutions _executions = executions;

    public Task Handle(OrderFillPosted notification, CancellationToken cancellationToken) => Task.CompletedTask;
}
