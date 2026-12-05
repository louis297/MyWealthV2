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
    public static IReadOnlyList<ReturnMonth> Of(IReadOnlyList<ReturnDayResult> days)
    {
        ArgumentNullException.ThrowIfNull(days);

        // A day has an index only when the time-weighted return of the period has a figure: then at least one day
        // closed a sub-period that was linked. With nothing linked (NoCapital) every index is standing at 1 and is none.
        var linked = days.Any(day => day.Index is not null && day.Status is ReturnDayStatus.Daily or ReturnDayStatus.Bridged);
        var months = new List<ReturnMonth>();
        (decimal Net, decimal Gross) standing = (1m, 1m);
        var incompleteSinceIndex = false;

        foreach (var group in days.GroupBy(day => (day.Date.Year, day.Date.Month)))
        {
            var monthDays = group.ToList();
            var before = standing;
            var approximate = incompleteSinceIndex;
            DateOnly? through = null;
            foreach (var day in monthDays)
            {
                if (day.Status == ReturnDayStatus.Incomplete)
                {
                    approximate = true;
                    incompleteSinceIndex = true;
                }

                if (linked && day.Index is { } index && day.GrossIndex is { } grossIndex)
                {
                    standing = (index, grossIndex);
                    through = day.Date;
                    incompleteSinceIndex = false;
                }
            }

            var (from, to) = (monthDays[0], monthDays[^1]);
            months.Add(new ReturnMonth(
                $"{group.Key.Year:D4}-{group.Key.Month:D2}",
                from.Date,
                to.Date,
                to.Date.DayNumber - from.Date.DayNumber + 1,
                through,
                to.Complete ? to.Value : null,
                SumOf(monthDays, day => day.MoneyIn),
                SumOf(monthDays, day => day.MoneyOut),
                SumOf(monthDays, day => day.AdvisoryFee),
                approximate,
                Figure(through, before.Net, standing.Net),
                Figure(through, before.Gross, standing.Gross)));
        }

        return months;
    }

    /// <summary>R2: the return between the standing index before the month and at its end, and the return to date.</summary>
    private static ReturnMonthFigure Figure(DateOnly? through, decimal before, decimal end) =>
        through is null
            ? new ReturnMonthFigure(null, null)
            : new ReturnMonthFigure(Percent(end / before), Percent(end));

    private static decimal Percent(decimal growth) =>
        decimal.Round((growth - 1m) * 100m, AccountReturn.PercentDecimalPlaces, MidpointRounding.AwayFromZero);

    /// <summary>R3: the sum of the days of a month; none when a day it holds has none.</summary>
    private static decimal? SumOf(IEnumerable<ReturnDayResult> days, Func<ReturnDayResult, decimal?> amount)
    {
        var sum = 0m;
        foreach (var day in days)
        {
            if (amount(day) is not { } value)
            {
                return null;
            }

            sum += value;
        }

        return sum;
    }
}
