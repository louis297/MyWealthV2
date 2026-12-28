namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a fund return reads (docs/features/fund-update.md R10 to R14).</summary>
public sealed record FundReturnInputs(FundPriceSeries Prices);

/// <summary>A return of a period: its factor, and as a percentage; annualised when the period is longer than 366 days (R10, R11).</summary>
public sealed record FundReturnFigure(decimal Factor, decimal ReturnPercent, decimal? AnnualisedPercent)
{
    /// <summary>R11: 366 and not 365, so that a year with a 29 February is not annualised.</summary>
    public const int LongestPlainPeriod = 366;

    private const int DaysInAYear = 365;

    /// <summary>R10, R11: the return from <paramref name="opening"/> to <paramref name="closing"/> over <paramref name="dayCount"/>
    /// days.</summary>
    internal static FundReturnFigure Between(decimal opening, decimal closing, int dayCount)
    {
        var factor = decimal.Round(closing / opening, 10, MidpointRounding.AwayFromZero);
        return new FundReturnFigure(
            factor, Percent(factor, 4), dayCount > LongestPlainPeriod ? PercentOf(Math.Pow((double)factor, (double)DaysInAYear / dayCount), 4) : null);
    }

    /// <summary>A factor as a percentage, half away from zero.</summary>
    private static decimal Percent(decimal factor, int decimals) => decimal.Round((factor - 1m) * 100m, decimals, MidpointRounding.AwayFromZero);

    private static decimal PercentOf(double factor, int decimals) =>
        decimal.Round((decimal)((factor - 1d) * 100d), decimals, MidpointRounding.AwayFromZero);
}

/// <summary>
/// The return of a managed fund over a period of days (docs/features/fund-update.md R9 to R15): before tax the change of its published
/// unit price, and nothing else. The one place that works a fund return out. Nothing of it is stored.
/// </summary>
public sealed record FundReturn(
    DateOnly From, DateOnly To, int DayCount, FundPriceOfDay Opening, FundPriceOfDay Closing, FundReturnFigure BeforeTax)
{
    /// <summary>R9: the return from the end of the day before <paramref name="from"/> to the end of <paramref name="to"/>. With no
    /// <paramref name="from"/>, or one on or before the first price day, it runs from the first price day.</summary>
    public static FundReturn Of(FundReturnInputs inputs, DateOnly? from, DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Prices.FirstPriceDay is not { } first || to < first)
        {
            throw new DomainException("A managed fund has no return before its first price day.");
        }

        var start = from is { } day && day > first ? day : first.AddDays(1);
        var openingDay = start.AddDays(-1);
        var dayCount = to.DayNumber - openingDay.DayNumber;
        var (opening, closing) = (inputs.Prices.PriceOf(openingDay), inputs.Prices.PriceOf(to));
        return new FundReturn(start, to, dayCount, opening, closing, FundReturnFigure.Between(opening.Price, closing.Price, dayCount));
    }
}
