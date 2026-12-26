using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation.EventHandlers;

/// <summary>Fund-dealing R38: when an instruction is dealt, a confirmation of it for the Customer of its Account, whatever their
/// status. No choice of a Customer is read.</summary>
public sealed class QueueUnitConfirmation(IApplicationDbContext db, ReportEventExecutions executions)
    : INotificationHandler<DealingInstructionDealt>
{
    public async Task Handle(DealingInstructionDealt notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var customer = await (
                from instruction in db.DealingInstructions.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on instruction.AccountId equals account.Id
                join user in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals user.Id
                where instruction.TenantId == notification.TenantId && instruction.PublicId == notification.DealingInstructionId
                select new { user.Id, user.PublicId })
            .SingleOrDefaultAsync(cancellationToken);
        if (customer is null)
        {
            return;
        }

        var snapshot = new UnitConfirmationSnapshot(customer.PublicId, notification.DealingInstructionId);
        await executions.QueueAsync(
            notification.TenantId,
            CustomerUnitConfirmationReportRequests.ReportCode,
            customer.Id,
            snapshot.ToJson(),
            snapshot.EventKey,
            readChoice: false,
            triggeredByUserId: null,
            cancellationToken);
    }
}
