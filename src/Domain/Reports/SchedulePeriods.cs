namespace MyWealthV2.Domain.Reports;

/// <summary>The first and the last day of a schedule period, both in the period.</summary>
public readonly record struct SchedulePeriodDays(DateOnly First, DateOnly Last);

/// <summary>
/// The one place the days of a schedule period are worked out (docs/features/report-schedule-period.md R4, R7). It reads
/// no clock and no store: the run day is given.
/// </summary>
public static class SchedulePeriods
{
    /// <summary>
    /// R4: the latest whole calendar period of <paramref name="period"/>'s length that ended before
    /// <paramref name="runDay"/>.
    /// </summary>
    public static SchedulePeriodDays Resolve(SchedulePeriod period, DateOnly runDay)
    {
        var months = period switch
        {
            SchedulePeriod.LastMonth => 1,
            SchedulePeriod.LastQuarter => 3,
            SchedulePeriod.LastHalfYear => 6,
            SchedulePeriod.LastYear => 12,
            _ => throw new ArgumentOutOfRangeException(nameof(period), period, "Unknown schedule period.")
        };

        // The period that holds the run day starts on the first day of its first month; the one before ends the day before.
        var startMonth = (runDay.Month - 1) / months * months + 1;
        var current = new DateOnly(runDay.Year, startMonth, 1);
        return new SchedulePeriodDays(current.AddMonths(-months), current.AddDays(-1));
    }

    /// <summary>R3: the period of a name with exactly that spelling, or none.</summary>
    public static SchedulePeriod? TryParse(string? name) => name switch
    {
        nameof(SchedulePeriod.LastMonth) => SchedulePeriod.LastMonth,
        nameof(SchedulePeriod.LastQuarter) => SchedulePeriod.LastQuarter,
        nameof(SchedulePeriod.LastHalfYear) => SchedulePeriod.LastHalfYear,
        nameof(SchedulePeriod.LastYear) => SchedulePeriod.LastYear,
        _ => null
    };
}
