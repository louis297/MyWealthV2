namespace MyWealthV2.Domain.Performance;

/// <summary>The time-weighted return of a month and the return from the start of the period to its end, in percent
/// (performance-report R2).</summary>
public sealed record ReturnMonthFigure(decimal? ReturnPercent, decimal? ToDatePercent);

/// <summary>
/// A calendar month, by UTC date, that holds a day of a period (performance-report R1–R3): its days in the period, the
/// latest of them that has an index, the value at its end, the money of its days and its return, net and gross.
/// </summary>
public sealed record ReturnMonth(
    string Month,
    DateOnly From,
    DateOnly To,
    int DayCount,
    DateOnly? Through,
    decimal? EndValue,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? AdvisoryFees,
    bool Approximate,
    ReturnMonthFigure Net,
    ReturnMonthFigure Gross);

/// <summary>The months of the days of a result (performance-report R1–R3). No I/O and no clock.</summary>
public static class ReturnMonths
{
    /// <param name="days">The days of a result, oldest first, as <see cref="AccountReturn.Compute"/> gives them.</param>
    public static IReadOnlyList<ReturnMonth> Of(IReadOnlyList<ReturnDayResult> days) => [];
}
