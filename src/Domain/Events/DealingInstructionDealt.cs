namespace MyWealthV2.Domain.Events;

/// <summary>
/// Fund-dealing R38: an instruction became <c>Dealt</c>. Values only: the Tenant, the PublicId of the instruction and the
/// platform time of the deal.
/// </summary>
public class DealingInstructionDealt : BaseEvent
{
    public DealingInstructionDealt(int tenantId, Guid dealingInstructionId, DateTimeOffset occurredAt)
    {
        TenantId = tenantId;
        DealingInstructionId = dealingInstructionId;
        OccurredAt = occurredAt;
    }

    public int TenantId { get; }

    public Guid DealingInstructionId { get; }

    public DateTimeOffset OccurredAt { get; }
}
