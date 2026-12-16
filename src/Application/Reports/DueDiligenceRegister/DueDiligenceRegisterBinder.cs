using System.Globalization;
using System.Text.Json;
using FluentValidation.Results;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>The bound parameters of a register: the last day of the counting year, when one was named, and the snapshot an
/// execution stores (due-diligence-file-and-register R34, R35, R39).</summary>
public sealed record DueDiligenceRegisterBinding(DateOnly? To, string SnapshotJson);

/// <summary>
/// Due-diligence-file-and-register R34, R35: the parameters of the Due Diligence Register. A request takes
/// <c>{ "to": "yyyy-MM-dd" }</c> or <c>{}</c>, a schedule <c>{}</c>. A <c>to</c> that is no day in its range is refused
/// at <c>to</c>; a value of another type, and any other field, at <c>parameters</c>.
/// </summary>
public static class DueDiligenceRegisterBinder
{
    public const string Code = "due-diligence-register";

    public const string ToMessage = "to must be a day from 2000-01-01 to the current day.";

    public const string ScheduleToMessage =
        "A schedule counts the year that ends on the day before each run and takes no to.";

    public const string ParametersMessage = "parameters are not valid.";

    private static readonly DateOnly FirstDay = new(2000, 1, 1);

    /// <summary>R34: a request by hand; <paramref name="today"/> is the platform's UTC date.</summary>
    public static DueDiligenceRegisterBinding Bind(JsonElement parameters, DateOnly today)
    {
        var to = ReadTo(parameters);
        if (to is null)
        {
            return new DueDiligenceRegisterBinding(null, "{}");
        }

        var day = Day(to) is { } parsed && parsed >= FirstDay && parsed <= today
            ? parsed
            : throw Failure("to", ToMessage);
        return Snapshot(day);
    }

    /// <summary>R35: the parameters of a schedule, <c>{}</c>.</summary>
    public static string BindSchedule(JsonElement parameters)
    {
        if (ReadTo(parameters) is not null)
        {
            throw Failure("to", ScheduleToMessage);
        }

        return "{}";
    }

    /// <summary>R42: the stored snapshot of an execution, checked when it was stored; no check by the clock.</summary>
    public static DueDiligenceRegisterBinding BindSnapshot(JsonElement parameters) =>
        ReadTo(parameters) is { } to && Day(to) is { } day ? Snapshot(day) : new DueDiligenceRegisterBinding(null, "{}");

    private static DueDiligenceRegisterBinding Snapshot(DateOnly day) =>
        new(day, JsonSerializer.Serialize(new { to = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }));

    /// <summary>The text of <c>to</c>, or null when it is left out or null; any other shape is refused.</summary>
    private static string? ReadTo(JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Object)
        {
            throw Failure("parameters", ParametersMessage);
        }

        string? to = null;
        foreach (var property in parameters.EnumerateObject())
        {
            if (!string.Equals(property.Name, "to", StringComparison.OrdinalIgnoreCase))
            {
                throw Failure("parameters", ParametersMessage);
            }

            to = property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Null => null,
                _ => throw Failure("parameters", ParametersMessage)
            };
        }

        return to;
    }

    private static DateOnly? Day(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static ValidationException Failure(string key, string message) => new([new ValidationFailure(key, message)]);
}
