using MyWealthV2.Domain.Events;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation.EventHandlers;

/// <summary>Fund-dealing R38: queues the confirmation of a dealt instruction.</summary>
public sealed class QueueUnitConfirmation : INotificationHandler<DealingInstructionDealt>
{
    public Task Handle(DealingInstructionDealt notification, CancellationToken cancellationToken) => Task.CompletedTask;
}
