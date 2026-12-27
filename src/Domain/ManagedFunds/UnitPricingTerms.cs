namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The fields of a row of pricing settings: the four of docs/features/fund-units.md R9, the three of dealing
/// (docs/features/fund-dealing.md R4) and the two of pricing errors (docs/features/fund-pricing-errors.md R4). Those that are not
/// in the constructor have their starting values when they are not given.</summary>
public sealed record UnitPricingTerms(PricingWeekdays PricingWeekdays, int PriceDecimals, int UnitDecimals, decimal PriceMoveLimitPercent)
{
    /// <summary>Fund-dealing R4: the time of day in UTC until which an instruction gets the price of a pricing day.</summary>
    public TimeOnly CutOffTime { get; init; } = UnitPricingSettings.StartingCutOffTime;

    /// <summary>Fund-dealing R4: the least amount of an application, in the base currency; 0 is no minimum.</summary>
    public decimal MinimumApplicationAmount { get; init; }

    /// <summary>Fund-dealing R4: the least units an account may keep after a redemption; 0 is no minimum.</summary>
    public decimal MinimumHoldingUnits { get; init; }

    /// <summary>Fund-pricing-errors R4: the materiality threshold, as a percentage of the correct price.</summary>
    public decimal PricingErrorThresholdPercent { get; init; } = UnitPricingSettings.StartingPricingErrorThresholdPercent;

    /// <summary>Fund-pricing-errors R4: the least loss of an account that is compensated, in the base currency; 0 is no
    /// minimum.</summary>
    public decimal MinimumCompensationAmount { get; init; }

    /// <summary>R9: the starting values, which a firm sets to its governing document.</summary>
    public static UnitPricingTerms Starting { get; } = new(
        PricingWeekdays.MondayToFriday,
        UnitPricingSettings.StartingPriceDecimals,
        UnitPricingSettings.StartingUnitDecimals,
        UnitPricingSettings.StartingPriceMoveLimitPercent);
}
