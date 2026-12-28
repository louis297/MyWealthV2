using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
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

    /// <summary>The prices of the example with one on each Friday, so that the 60 weekly returns have the standard deviation that §1.1 takes as
    /// given, 6.84% a year: a line from 1.0000 to 1.0485 with every second Friday about 0.0097 above it.</summary>
    public static FundPriceSeries WeeklyPrices() => Series(
    [
        (FirstPriceDay, 1.0000m), (OpeningDay, 1.0150m), (AppliedDay, 1.0420m),
        .. Enumerable.Range(0, 61).Select(week => (new DateOnly(2027, 2, 5).AddDays(7 * week), decimal.Round(
            1m + (0.0485m * week / 60m) + (week % 2 == 0 ? 0m : week < 12 ? 0.0096m : 0.0097m), 4, MidpointRounding.AwayFromZero)))
    ]);

    /// <summary>Everything the figures of §1.1 rest on.</summary>
    public static FundUpdateInputs Example() => new(
        QuarterEnd, FirstPriceDay, new FundReturnInputs(WeeklyPrices(), TaxHistory()), FundAssetFixtures.NetAssetValue, true, FundAssetFixtures.Example(),
        [
            new FundValueOfDay(OpeningDay.AddDays(1), 1_121_312.96m, true),
            .. Enumerable.Range(2, 364).Select(day => new FundValueOfDay(OpeningDay.AddDays(day), 980_000m, true)),
            new FundValueOfDay(QuarterEnd, FundAssetFixtures.NetAssetValue, true)
        ],
        [new FundChargeOfDay(QuarterEnd, FundChargeKind.ManagementFee, 9_842.17260274m, true), new FundChargeOfDay(QuarterEnd, FundChargeKind.Expense, 7_351m, true)],
        TargetMix(), Settings());

    public static FundTargetInvestmentMix TargetMix() => FundTargetInvestmentMix.First(
        DealingFixtures.Fund(),
        [
            new(AssetCategory.CashAndCashEquivalents, 10), new(AssetCategory.InternationalFixedInterest, 5), new(AssetCategory.AustralasianEquities, 45),
            new(AssetCategory.InternationalEquities, 30), new(AssetCategory.ListedProperty, 10)
        ],
        41, new DateTimeOffset(2028, 3, 20, 1, 0, 0, TimeSpan.Zero));

    /// <summary>The settings of §8.1, or of <paramref name="terms"/>.</summary>
    public static FundUpdateSettings Settings(FundUpdateTerms? terms = null) => FundUpdateSettings.First(
        DealingFixtures.Fund(),
        terms ?? new FundUpdateTerms(
            "Demo Wealth Investment Funds", "The North Balanced Fund invests in a mix of shares, listed property and cash.",
            "https://demowealth.example.test/risk-profile", "https://disclose-register.example.test/offers/NBF",
            KeyPersonnel: [new KeyPersonTerms("Rua Example", "Chief investment officer", new DateOnly(2026, 10, 1))]),
        41, "Alex Admin", new DateOnly(2028, 4, 1), new DateTimeOffset(2028, 4, 1, 1, 0, 0, TimeSpan.Zero));
}
