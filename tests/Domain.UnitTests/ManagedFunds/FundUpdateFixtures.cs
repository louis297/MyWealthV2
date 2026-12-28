using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>The days and the prices of docs/features/fund-update.md §1.1.</summary>
internal static class FundUpdateFixtures
{
    public static readonly DateOnly FirstPriceDay = new(2027, 2, 1);
    public static readonly DateOnly OpeningDay = new(2027, 3, 31);
    public static readonly DateOnly AppliedDay = new(2028, 1, 3);
    public static readonly DateOnly QuarterEnd = new(2028, 3, 31);

    /// <summary>The published prices that the figures read.</summary>
    public static FundPriceSeries Prices() => Series(
        (FirstPriceDay, 1.0000m), (OpeningDay, 1.0150m), (AppliedDay, 1.0420m), (QuarterEnd, 1.0485m));

    public static readonly DateOnly MultiRatePieFrom = new(2027, 12, 29);

    /// <summary>The attributions of §1.1: the three days of quarter 3, a day of quarter 4 before quarter 3 is applied, and one after
    /// it.</summary>
    public static IReadOnlyList<AttributedDay> Attributions { get; } =
    [
        new(new DateOnly(2027, 12, 29), 1_000_000m, 5_000.00m, 350.00m, 0m, true),
        new(new DateOnly(2027, 12, 30), 1_000_000m, -800.00m, 0m, 0m, true),
        new(new DateOnly(2027, 12, 31), 800_000m, 300.00m, 0m, 400.00m, true),
        new(new DateOnly(2028, 1, 2), 800_000m, 80.00m, 0m, 0m, true),
        new(new DateOnly(2028, 3, 29), 800_000m, 7_920.00m, 600.00m, 1_000.00m, true)
    ];

    /// <summary>Quarter 3, applied at the price of Monday 3 January.</summary>
    public static readonly AppliedTaxQuarter QuarterThree = new(new DateOnly(2027, 12, 31), AppliedDay, 1.0420m);

    /// <summary>Quarter 4, applied after the quarter end.</summary>
    public static readonly AppliedTaxQuarter QuarterFour = new(QuarterEnd, new DateOnly(2028, 4, 3), 1.0500m);

    public static FundTaxHistory TaxHistory(DateOnly? through = null, params AppliedTaxQuarter[] quarters) =>
        new(MultiRatePieFrom, through ?? QuarterEnd, Attributions, quarters.Length == 0 ? [QuarterThree, QuarterFour] : quarters);

    public static FundPriceSeries Series(params (DateOnly Day, decimal Price)[] prices) =>
        FundPriceSeries.Of(prices.Select(price => new FundPriceOfDay(price.Day, price.Price)));
}
