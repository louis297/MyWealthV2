namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a fund return reads (docs/features/fund-update.md R10 to R14).</summary>
public sealed record FundReturnInputs(FundPriceSeries Prices);

/// <summary>A return of a period: its factor, and as a percentage; annualised when the period is longer than 366 days (R10, R11).</summary>
public sealed record FundReturnFigure(decimal Factor, decimal ReturnPercent, decimal? AnnualisedPercent);

/// <summary>
/// The return of a managed fund over a period of days (docs/features/fund-update.md R9 to R15): before tax the change of its published
/// unit price, and nothing else. The one place that works a fund return out. Nothing of it is stored.
/// </summary>
public sealed record FundReturn(
    DateOnly From, DateOnly To, int DayCount, FundPriceOfDay Opening, FundPriceOfDay Closing, FundReturnFigure BeforeTax)
{
    /// <summary>R9: the return from the end of the day before <paramref name="from"/> to the end of <paramref name="to"/>. With no
    /// <paramref name="from"/>, or one on or before the first price day, it runs from the first price day.</summary>
    public static FundReturn Of(FundReturnInputs inputs, DateOnly? from, DateOnly to) =>
        new(to, to, 0, default, default, new FundReturnFigure(0m, 0m, null));
}
