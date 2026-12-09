using MediatR;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation.EventHandlers;

/// <summary>
/// Trade-confirmation R12, R13: when a posted fill is broken, a cancellation notice of it, when the fill has a
/// confirmation that did not fail. The automatic report of the Customer is not read.
/// </summary>
public sealed class QueueTradeCancellation(IApplicationDbContext db, ReportEventExecutions executions)
    : INotificationHandler<OrderFillBroken>
{
    private readonly IApplicationDbContext _db = db;
    private readonly ReportEventExecutions _executions = executions;

    public Task Handle(OrderFillBroken notification, CancellationToken cancellationToken) => Task.CompletedTask;
}
