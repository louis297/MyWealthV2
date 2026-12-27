namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// One pricing day of a pricing error (docs/features/fund-pricing-errors.md R10, R11, R19): the unit price that was published
/// with the figures it was worked out from, and beside it the net asset value and the price the day should have had.
/// </summary>
public class PricingErrorDay : BaseEntity
{
    private PricingErrorDay()
    {
    }

    public int TenantId { get; private set; }

    public int PricingErrorId { get; private set; }

    public int UnitPriceId { get; private set; }

    public DateOnly Date { get; private set; }

    public decimal PublishedPrice { get; private set; }

    public UnitPriceBasis Basis { get; private set; }

    /// <summary>R7: the net asset value of the record, or the one that was stated.</summary>
    public decimal PricedNetAssetValue { get; private set; }

    public decimal UnitsOnIssue { get; private set; }

    public int PriceDecimals { get; private set; }

    /// <summary>As the firm states it.</summary>
    public decimal CorrectNetAssetValue { get; private set; }

    public decimal CorrectPrice { get; private set; }

    /// <summary>Above 0 when the published price was too high.</summary>
    public decimal ErrorPercent { get; private set; }

    /// <summary>R4: of the settings of the day.</summary>
    public decimal ThresholdPercent { get; private set; }

    public bool ReachesThreshold { get; private set; }

    /// <summary>R19: over the days that carry its value.</summary>
    public decimal ManagementFeeExcess { get; private set; }

    /// <summary>R10: its unit price can be in no other error; no longer once the error is not material.</summary>
    public bool Live { get; private set; }

    /// <summary>R11: below 0 when the day was understated.</summary>
    public decimal Overstatement => 0m;
}
