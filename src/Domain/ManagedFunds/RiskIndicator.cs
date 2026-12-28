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
    public const int FullWeeks = 260;
    public const int LeastWeeks = 52;

    private const int WeeksInAYear = 52;
    private const int DaysInAWeek = 7;

    /// <summary>Schedule 4 clause 6(1)(b) of the Financial Markets Conduct Regulations 2014: the least annualised standard deviation of
    /// the categories 2 to 7. They change only with an amendment to the spec.</summary>
    public static IReadOnlyList<double> Bands { get; } = [0.005, 0.02, 0.05, 0.10, 0.15, 0.25];

    /// <summary>The indicator of a fund that has a price on or before <paramref name="quarterEnd"/>.</summary>
    public static RiskIndicator Of(FundPriceSeries prices, DateOnly quarterEnd)
    {
        ArgumentNullException.ThrowIfNull(prices);
        var first = prices.FirstPriceDay is { } day && day <= quarterEnd
            ? day
            : throw new DomainException("A managed fund has no risk indicator before its first price day.");
        var weeks = Math.Min((quarterEnd.DayNumber - first.DayNumber) / DaysInAWeek, FullWeeks);
        var points = Enumerable.Range(0, weeks + 1).Select(week => prices.PriceOf(quarterEnd.AddDays(-DaysInAWeek * week))).ToList();
        var (from, days) = (quarterEnd.AddDays(-DaysInAWeek * weeks), points.Select(point => point.Date).Distinct().ToList());
        if (weeks < LeastWeeks)
        {
            return new RiskIndicator(null, null, weeks, from, quarterEnd, RiskIndicatorBasis.NotAvailable, days);
        }

        var deviation = AnnualisedStandardDeviation([.. points.Zip(points.Skip(1), (later, earlier) => WeeklyReturn(earlier.Price, later.Price))]);
        return new RiskIndicator(
            CategoryOf(deviation), decimal.Round((decimal)(deviation * 100d), 2, MidpointRounding.AwayFromZero), weeks, from, quarterEnd,
            weeks == FullWeeks ? RiskIndicatorBasis.FundReturns : RiskIndicatorBasis.FundReturnsShort, days);
    }

    public static decimal WeeklyReturn(decimal earlier, decimal later) => decimal.Round((later / earlier) - 1m, 10, MidpointRounding.AwayFromZero);

    /// <summary>R26: of two returns or more, as a fraction.</summary>
    public static double AnnualisedStandardDeviation(IReadOnlyList<decimal> returns)
    {
        ArgumentNullException.ThrowIfNull(returns);
        var mean = returns.Sum() / returns.Count;
        var squares = returns.Sum(value => (value - mean) * (value - mean));
        return Math.Sqrt((double)(WeeksInAYear * squares / (returns.Count - 1)));
    }

    /// <summary>The category, from 1 to 7, that a <paramref name="deviation"/>, a fraction that is not rounded, falls in: a bound belongs
    /// to the category above it.</summary>
    public static int CategoryOf(double deviation) => Bands.Count(least => deviation >= least) + 1;
}
