namespace MyWealthV2.Domain.Events;

/// <summary>
/// Fund-pricing-errors R37: a pricing error became <c>Applied</c>. Values only: the Tenant, the PublicId of the error and the
/// platform time at which it was applied.
/// </summary>
public class PricingErrorApplied : BaseEvent
{
    public PricingErrorApplied(int tenantId, Guid pricingErrorId, DateTimeOffset occurredAt)
    {
        TenantId = tenantId;
        PricingErrorId = pricingErrorId;
        OccurredAt = occurredAt;
    }

    public int TenantId { get; }

    public Guid PricingErrorId { get; }

    public DateTimeOffset OccurredAt { get; }
}
