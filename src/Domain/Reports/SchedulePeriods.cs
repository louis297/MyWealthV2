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
    public static SchedulePeriodDays Resolve(SchedulePeriod period, DateOnly runDay) =>
        throw new NotImplementedException();

    /// <summary>R3: the period of a name with exactly that spelling, or none.</summary>
    public static SchedulePeriod? TryParse(string? name) => throw new NotImplementedException();
}
