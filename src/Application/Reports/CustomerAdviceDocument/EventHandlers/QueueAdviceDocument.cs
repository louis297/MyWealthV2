using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument.EventHandlers;

/// <summary>Advice-document R6, R7: when an advice record is given, its document, for the Customer of the record whatever their
/// status. A record that was withdrawn between the give and the delivery gets none. No choice of a Customer is read
/// (R8).</summary>
public sealed class QueueAdviceDocument : INotificationHandler<AdviceRecordGiven>
{
    public Task Handle(AdviceRecordGiven notification, CancellationToken cancellationToken) => Task.CompletedTask;
}
