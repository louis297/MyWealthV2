namespace MyWealthV2.Domain.Events;

/// <summary>
/// Trade-confirmation R4: a <c>Posted</c> fill of an order became <c>Broken</c>, with the outcome <c>Reversed</c> or
/// <c>NotApplied</c>. Values only: the Tenant, the PublicIds of the order and the fill, and the platform time of the
/// break.
/// </summary>
public class OrderFillBroken : BaseEvent
{
    public OrderFillBroken(int tenantId, Guid orderId, Guid fillId, DateTimeOffset occurredAt)
    {
        TenantId = tenantId;
        OrderId = orderId;
        FillId = fillId;
        OccurredAt = occurredAt;
    }

    public int TenantId { get; }

    public Guid OrderId { get; }

    public Guid FillId { get; }

    public DateTimeOffset OccurredAt { get; }
}
