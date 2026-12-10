using System.Text.Json;

namespace MyWealthV2.Application.Reports.FeeIncome;

/// <summary>
/// The parameters of the Fee Income Report (docs/features/fee-income-report.md R24, R26): <c>{ from, to }</c> on a
/// request and in the snapshot of an execution, both required and checked by the platform's clock; <c>{ period }</c>
/// on a schedule, by the rules of every report of the firm over a period (<see cref="FirmPeriodBinder"/>).
/// </summary>
public static class FeeIncomeBinder
{
    public const string Code = "fee-income";

    /// <summary>R24: a request by hand, or the snapshot of an execution; <paramref name="today"/> is the platform's UTC date.</summary>
    public static FirmPeriodBinding Bind(JsonElement parameters, DateOnly today) => FirmPeriodBinder.Bind(parameters, today);

    /// <summary>R26: the stored parameters of a schedule, <c>{ period }</c>.</summary>
    public static string BindSchedule(JsonElement parameters) => FirmPeriodBinder.BindSchedule(parameters);

    /// <summary>R26: the snapshot of a run on <paramref name="runDay"/>, with the first and the last day of its period
    /// (report-schedule-period R4). No check by the clock: the job makes it (R27).</summary>
    public static FirmPeriodBinding RunSnapshot(JsonElement scheduleParameters, DateOnly runDay) =>
        FirmPeriodBinder.RunSnapshot(scheduleParameters, runDay);
}
