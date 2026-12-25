namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>The four fields of a row of pricing settings as a body has them (docs/features/fund-units.md R9). The decimals
/// are read as numbers, so that a fraction is refused at its field.</summary>
public interface IUnitPricingTermsInput
{
    IReadOnlyList<string>? PricingWeekdays { get; }

    decimal? PriceDecimals { get; }

    decimal? UnitDecimals { get; }

    decimal? PriceMoveLimitPercent { get; }
}
