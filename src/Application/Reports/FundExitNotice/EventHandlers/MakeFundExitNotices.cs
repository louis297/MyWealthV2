using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.FundExitNotice.EventHandlers;

/// <summary>Fund-tax-statements R23: when a fund tax quarter is applied, a notice for each unit holder who had left. No choice of a
/// Customer is read. A line with any other outcome gets none.</summary>
public sealed class MakeFundExitNotices(IApplicationDbContext db, ReportEventExecutions executions) : INotificationHandler<FundTaxQuarterApplied>
{
    public Task Handle(FundTaxQuarterApplied notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return FundExitNotices.QueueAsync(db, executions, notification.TenantId, notification.FundTaxQuarterId, triggeredByUserId: null, cancellationToken);
    }
}
