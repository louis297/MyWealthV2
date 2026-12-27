using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.CustomerPricingErrorNotice.EventHandlers;

/// <summary>Fund-pricing-errors R37: when a pricing error is applied, a notice for each Account that got too little, also when it is
/// below the least compensation or paid outside the platform. No choice of a Customer is read. An Account that got too much gets
/// none.</summary>
public sealed class QueuePricingErrorNotices(IApplicationDbContext db, ReportEventExecutions executions)
    : INotificationHandler<PricingErrorApplied>
{
    public async Task Handle(PricingErrorApplied notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var lines = await (
                from line in db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
                join error in db.PricingErrors.IgnoreQueryFilters().AsNoTracking() on line.PricingErrorId equals error.Id
                join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on line.AccountId equals account.Id
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                where error.TenantId == notification.TenantId && error.PublicId == notification.PricingErrorId
                      && line.Position == CompensationPosition.Disadvantaged
                orderby line.Id
                select new { line.PublicId, customer.Id, CustomerId = customer.PublicId })
            .ToListAsync(cancellationToken);
        foreach (var line in lines)
        {
            var snapshot = new PricingErrorNoticeSnapshot(line.CustomerId, notification.PricingErrorId, line.PublicId);
            await executions.QueueAsync(
                notification.TenantId,
                CustomerPricingErrorNoticeReportRequests.ReportCode,
                line.Id,
                snapshot.ToJson(),
                snapshot.EventKey,
                readChoice: false,
                triggeredByUserId: null,
                cancellationToken);
        }
    }
}
