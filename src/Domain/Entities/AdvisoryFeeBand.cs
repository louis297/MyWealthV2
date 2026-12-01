namespace MyWealthV2.Domain.Entities;

/// <summary>A stored band row of an <see cref="AdvisoryFeeSchedule"/>.</summary>
public class AdvisoryFeeBand : BaseEntity
{
    private AdvisoryFeeBand()
    {
    }

    public int TenantId { get; private set; }

    public int AdvisoryFeeScheduleId { get; private set; }

    public decimal FromAmount { get; private set; }

    public decimal RatePercent { get; private set; }

    internal static AdvisoryFeeBand Create(int tenantId, decimal fromAmount, decimal ratePercent) =>
        new()
        {
            TenantId = tenantId,
            FromAmount = fromAmount,
            RatePercent = ratePercent
        };
}
