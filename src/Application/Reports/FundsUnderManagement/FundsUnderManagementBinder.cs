using System.Text.Json;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The parameters of the Funds Under Management Report (docs/features/funds-under-management-report.md R24, R26):
/// <c>{ from, to }</c> on a request and in the snapshot of an execution, both required and checked by the platform's
/// clock; <c>{ period }</c> on a schedule, by the rules of every report of the firm over a period
/// (<see cref="FirmPeriodBinder"/>).
/// </summary>
public static class FundsUnderManagementBinder
{
    public const string Code = "funds-under-management";

    public const int MaxDays = FirmPeriodBinder.MaxDays;

    public const string TooLongMessage = FirmPeriodBinder.TooLongMessage;

    public const string PeriodRequiredMessage = FirmPeriodBinder.PeriodRequiredMessage;

    public const string ScheduleDatesMessage = FirmPeriodBinder.ScheduleDatesMessage;

    /// <summary>R24: a request by hand, or the snapshot of an execution; <paramref name="today"/> is the platform's UTC date.</summary>
    public static FundsUnderManagementBinding Bind(JsonElement parameters, DateOnly today) =>
        Of(FirmPeriodBinder.Bind(parameters, today));

    /// <summary>R26: the stored parameters of a schedule, <c>{ period }</c>.</summary>
    public static string BindSchedule(JsonElement parameters) => FirmPeriodBinder.BindSchedule(parameters);

    /// <summary>R26: the snapshot of a run on <paramref name="runDay"/>, with the first and the last day of its period
    /// (report-schedule-period R4). No check by the clock: the job makes it (R27).</summary>
    public static FundsUnderManagementBinding RunSnapshot(JsonElement scheduleParameters, DateOnly runDay) =>
        Of(FirmPeriodBinder.RunSnapshot(scheduleParameters, runDay));

    private static FundsUnderManagementBinding Of(FirmPeriodBinding binding) => new(binding.From, binding.To, binding.SnapshotJson);
}

/// <summary>The bound period of the report and the snapshot an execution stores.</summary>
public sealed record FundsUnderManagementBinding(DateOnly From, DateOnly To, string SnapshotJson);
