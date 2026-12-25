namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The four fields of a row of pricing settings (docs/features/fund-units.md R9).</summary>
public sealed record UnitPricingTerms(PricingWeekdays PricingWeekdays, int PriceDecimals, int UnitDecimals, decimal PriceMoveLimitPercent)
{
    /// <summary>R9: the starting values, which a firm sets to its governing document.</summary>
    public static UnitPricingTerms Starting { get; } = new(
        PricingWeekdays.MondayToFriday,
        UnitPricingSettings.StartingPriceDecimals,
        UnitPricingSettings.StartingUnitDecimals,
        UnitPricingSettings.StartingPriceMoveLimitPercent);
}
