namespace MyWealthV2.Domain.Events;

/// <summary>
/// Fund-tax-statements R23: a fund tax quarter became <c>Applied</c>. Values only: the Tenant, the PublicId of the quarter and the
/// platform time at which it was applied.
/// </summary>
public class FundTaxQuarterApplied : BaseEvent
{
    public FundTaxQuarterApplied(int tenantId, Guid fundTaxQuarterId, DateTimeOffset occurredAt)
    {
        TenantId = tenantId;
        FundTaxQuarterId = fundTaxQuarterId;
        OccurredAt = occurredAt;
    }

    public int TenantId { get; }

    public Guid FundTaxQuarterId { get; }

    public DateTimeOffset OccurredAt { get; }
}
