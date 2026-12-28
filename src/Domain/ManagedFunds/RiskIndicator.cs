namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a risk indicator rests on (docs/features/fund-update.md R26).</summary>
public enum RiskIndicatorBasis
{
    /// <summary>Five years of weekly returns of the fund.</summary>
    FundReturns = 0,

    /// <summary>A year of weekly returns of the fund, or more, and fewer than five.</summary>
    FundReturnsShort = 1,

    /// <summary>Less than a year: no category is worked out.</summary>
    NotAvailable = 2
}

/// <summary>
/// The risk indicator of a fund at a quarter end: one of seven categories, by how much its weekly returns differ from their mean over up
/// to five years (docs/features/fund-update.md R26). <c>From</c> is the first weekly point, and <c>PriceDays</c> the days whose price the
/// points read.
/// </summary>
public sealed record RiskIndicator(
    int? Category, decimal? AnnualisedStandardDeviationPercent, int Weeks, DateOnly From, DateOnly To, RiskIndicatorBasis Basis,
    IReadOnlyList<DateOnly> PriceDays)
{
    /// <summary>The indicator of a fund that has a price on or before <paramref name="quarterEnd"/>.</summary>
    public static RiskIndicator Of(FundPriceSeries prices, DateOnly quarterEnd) => new(0, 0m, -1, default, default, default, []);

    public static decimal WeeklyReturn(decimal earlier, decimal later) => 0m;

    /// <summary>R26: of two returns or more, as a fraction.</summary>
    public static double AnnualisedStandardDeviation(IReadOnlyList<decimal> returns) => 0d;

    /// <summary>The category, from 1 to 7, that a <paramref name="deviation"/>, a fraction that is not rounded, falls in: a bound belongs
    /// to the category above it.</summary>
    public static int CategoryOf(double deviation) => 0;
}
