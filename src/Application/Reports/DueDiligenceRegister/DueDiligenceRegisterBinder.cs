using System.Text.Json;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>The bound parameters of a register: the last day of the counting year, when one was named, and the snapshot an
/// execution stores (due-diligence-file-and-register R34, R35, R39).</summary>
public sealed record DueDiligenceRegisterBinding(DateOnly? To, string SnapshotJson);

/// <summary>
/// Due-diligence-file-and-register R34, R35: the parameters of the Due Diligence Register. A request takes
/// <c>{ "to": "yyyy-MM-dd" }</c> or <c>{}</c>, a schedule <c>{}</c>.
/// </summary>
public static class DueDiligenceRegisterBinder
{
    public const string Code = "due-diligence-register";

    public const string ToMessage = "to must be a day from 2000-01-01 to the current day.";

    public const string ScheduleToMessage =
        "A schedule counts the year that ends on the day before each run and takes no to.";

    public const string ParametersMessage = "parameters are not valid.";

    /// <summary>R34: a request by hand; <paramref name="today"/> is the platform's UTC date.</summary>
    public static DueDiligenceRegisterBinding Bind(JsonElement parameters, DateOnly today) => new(null, "{}");

    /// <summary>R35: the parameters of a schedule, <c>{}</c>.</summary>
    public static string BindSchedule(JsonElement parameters) => "{}";

    /// <summary>R42: the stored snapshot of an execution, checked when it was stored.</summary>
    public static DueDiligenceRegisterBinding BindSnapshot(JsonElement parameters) => new(null, "{}");
}
