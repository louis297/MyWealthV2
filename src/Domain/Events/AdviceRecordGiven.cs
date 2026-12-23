namespace MyWealthV2.Domain.Events;

/// <summary>
/// Advice-document R5: an advice record became <c>Given</c>. Values only: the Tenant, the PublicId of the record and the
/// platform time of the give.
/// </summary>
public class AdviceRecordGiven : BaseEvent
{
    public AdviceRecordGiven(int tenantId, Guid adviceRecordId, DateTimeOffset occurredAt)
    {
        TenantId = tenantId;
        AdviceRecordId = adviceRecordId;
        OccurredAt = occurredAt;
    }

    public int TenantId { get; }

    public Guid AdviceRecordId { get; }

    public DateTimeOffset OccurredAt { get; }
}
