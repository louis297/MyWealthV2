using FluentValidation.Results;
using MyWealthV2.Domain.Reports;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The <c>period</c> parameter of a report that takes a schedule period (docs/features/report-schedule-period.md R3, R8,
/// R9). A binder reads it as a string, so a value of another JSON type is refused as <c>parameters are not valid.</c>
/// </summary>
public static class SchedulePeriodParameter
{
    public const string Key = "period";

    public const string ForScheduleMessage = "period is for a schedule.";

    public const string NamesMessage = "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.";

    /// <summary>R8: a request by hand names its dates, never a period.</summary>
    public static void RefuseOnRequest(string? period)
    {
        if (period is not null)
            throw Failure(ForScheduleMessage);
    }

    /// <summary>R9: one of the four names, with exactly that spelling.</summary>
    public static SchedulePeriod Parse(string period) =>
        SchedulePeriods.TryParse(period) ?? throw Failure(NamesMessage);

    public static ValidationException Failure(string message) => new([new ValidationFailure(Key, message)]);
}
