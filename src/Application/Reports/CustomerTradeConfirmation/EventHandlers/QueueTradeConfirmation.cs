using MediatR;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation.EventHandlers;

/// <summary>
/// Trade-confirmation R10, R11, R13: when a fill is posted, a confirmation of it for the Customer of its Account, when the
/// report is turned on for that Customer and the fill still stands.
/// </summary>
public sealed class QueueTradeConfirmation(IApplicationDbContext db, ReportEventExecutions executions)
    : INotificationHandler<OrderFillPosted>
{
    public async Task Handle(OrderFillPosted notification, CancellationToken cancellationToken)
    {
        var fill = await TradeFills.FindAsync(db, notification.TenantId, notification.OrderId, notification.FillId, cancellationToken);

        // R10: a fill that is no longer Posted (it was broken in between) gets no confirmation.
        if (fill is null || fill.Status != OrderFillStatus.Posted)
        {
            return;
        }

        var snapshot = new TradeConfirmationSnapshot(fill.CustomerPublicId, notification.OrderId, notification.FillId, TradeDocuments.Confirmation);
        await executions.QueueAsync(
            notification.TenantId,
            CustomerTradeConfirmationReportRequests.ReportCode,
            fill.CustomerId,
            snapshot.ToJson(),
            snapshot.EventKey,
            readChoice: true,
            triggeredByUserId: null,
            cancellationToken);
    }
}

/// <summary>A fill of an order, with the Customer of the order's Account.</summary>
internal sealed record TradeFill(OrderFillStatus Status, int CustomerId, Guid CustomerPublicId);

internal static class TradeFills
{
    /// <summary>The fill <paramref name="fillId"/> of the order <paramref name="orderId"/> in the Tenant, or null. The
    /// Customer is the Customer of the order's Account, whatever their status (R10).</summary>
    public static Task<TradeFill?> FindAsync(
        IApplicationDbContext db, int tenantId, Guid orderId, Guid fillId, CancellationToken cancellationToken) =>
        (from fill in db.OrderFills.IgnoreQueryFilters().AsNoTracking()
         join order in db.Orders.IgnoreQueryFilters().AsNoTracking() on fill.OrderId equals order.Id
         join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on order.AccountId equals account.Id
         join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
         where fill.TenantId == tenantId && order.TenantId == tenantId && fill.PublicId == fillId && order.PublicId == orderId
         select new TradeFill(fill.Status, customer.Id, customer.PublicId))
        .SingleOrDefaultAsync(cancellationToken);
}
