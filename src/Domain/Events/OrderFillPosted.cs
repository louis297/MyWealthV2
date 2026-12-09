namespace MyWealthV2.Domain.Events;

/// <summary>
/// Trade-confirmation R4: a fill of an order became <c>Posted</c>. Values only: the Tenant, the PublicIds of the order
/// and the fill, and the platform time of the posting.
/// </summary>
public class OrderFillPosted : BaseEvent
{
    public OrderFillPosted(int tenantId, Guid orderId, Guid fillId, DateTimeOffset occurredAt)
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
