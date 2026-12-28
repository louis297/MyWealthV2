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

    public static FundPriceSeries Series(params (DateOnly Day, decimal Price)[] prices) =>
        FundPriceSeries.Of(prices.Select(price => new FundPriceOfDay(price.Day, price.Price)));
}
