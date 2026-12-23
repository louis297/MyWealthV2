using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument.EventHandlers;

/// <summary>Advice-document R6, R7: when an advice record is given, its document, for the Customer of the record whatever their
/// status. A record that was withdrawn between the give and the delivery gets none. No choice of a Customer is read
/// (R8).</summary>
public sealed class QueueAdviceDocument(IApplicationDbContext db, ReportEventExecutions executions)
    : INotificationHandler<AdviceRecordGiven>
{
    public async Task Handle(AdviceRecordGiven notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var record = await (
                from row in db.AdviceRecords.IgnoreQueryFilters().AsNoTracking()
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on row.CustomerId equals customer.Id
                where row.TenantId == notification.TenantId && row.PublicId == notification.AdviceRecordId
                select new { row.Status, row.CustomerId, CustomerPublicId = customer.PublicId })
            .SingleOrDefaultAsync(cancellationToken);

        // Whether the record has a document already is asked by its event key, where a first delivery that stopped halfway has
        // its job queued again (trade-confirmation R7).
        if (record is null || AdviceDocumentRule.Refusal(record.Status, null) is not null)
        {
            return;
        }

        var snapshot = new AdviceDocumentSnapshot(record.CustomerPublicId, notification.AdviceRecordId);
        await executions.QueueAsync(
            notification.TenantId,
            CustomerAdviceDocumentReportRequests.ReportCode,
            record.CustomerId,
            snapshot.ToJson(),
            snapshot.EventKey,
            readChoice: false,
            triggeredByUserId: null,
            cancellationToken);
    }
}
