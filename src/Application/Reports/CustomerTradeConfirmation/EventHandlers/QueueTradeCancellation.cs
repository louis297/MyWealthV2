using MediatR;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation.EventHandlers;

/// <summary>
/// Trade-confirmation R12, R13: when a posted fill is broken, a cancellation notice of it, when the fill has a
/// confirmation that did not fail. The automatic report of the Customer is not read: whoever got the first document
/// gets the second.
/// </summary>
public sealed class QueueTradeCancellation(IApplicationDbContext db, ReportEventExecutions executions)
    : INotificationHandler<OrderFillBroken>
{
    public async Task Handle(OrderFillBroken notification, CancellationToken cancellationToken)
    {
        var fill = await TradeFills.FindAsync(db, notification.TenantId, notification.OrderId, notification.FillId, cancellationToken);
        if (fill is null)
        {
            return;
        }

        var confirmationKey = TradeDocuments.KeyOf(notification.FillId, TradeDocuments.Confirmation);
        var confirmed = await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(row => row.TenantId == notification.TenantId && row.EventKey == confirmationKey && row.Status != "Failed"
                             && db.Reports.Any(report => report.Id == row.ReportId
                                                         && report.Code == CustomerTradeConfirmationReportRequests.ReportCode),
                cancellationToken);
        if (!confirmed)
        {
            return;
        }

        var snapshot = new TradeConfirmationSnapshot(fill.CustomerPublicId, notification.OrderId, notification.FillId, TradeDocuments.Cancellation);
        await executions.QueueAsync(
            notification.TenantId,
            CustomerTradeConfirmationReportRequests.ReportCode,
            fill.CustomerId,
            snapshot.ToJson(),
            snapshot.EventKey,
            readChoice: false,
            triggeredByUserId: null,
            cancellationToken);
    }
}
