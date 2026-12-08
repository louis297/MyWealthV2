namespace MyWealthV2.Domain.Reports;

/// <summary>
/// A schedule period (docs/features/report-schedule-period.md R3): the period a report schedule names in
/// <c>parameters.period</c> in place of dates. Each run turns it into a first and a last day (<see cref="SchedulePeriods"/>).
/// </summary>
public enum SchedulePeriod
{
    LastMonth = 0,
    LastQuarter = 1,
    LastHalfYear = 2,
    LastYear = 3
}
