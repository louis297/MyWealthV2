using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundsUnderManagement;

/// <summary>
/// The parameters of the Funds Under Management Report (docs/features/funds-under-management-report.md R24, R26):
/// <c>{ from, to }</c> on a request and in the snapshot of an execution, both required and checked by the platform's
/// clock; <c>{ period }</c> on a schedule.
/// </summary>
public static class FundsUnderManagementBinder
{
    public const string Code = "funds-under-management";

    public const int MaxDays = 366;

    public const string TooLongMessage = "A period covers at most 366 days.";

    public const string PeriodRequiredMessage = "period is required.";

    public const string ScheduleDatesMessage = "A schedule of this report takes period, not from and to.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>R24: a request by hand, or the snapshot of an execution; <paramref name="today"/> is the platform's UTC date.</summary>
    public static FundsUnderManagementBinding Bind(JsonElement parameters, DateOnly today)
    {
        var input = Read(parameters);

        // Report-schedule-period R8: a request names its dates, never a schedule period.
        SchedulePeriodParameter.RefuseOnRequest(input.Period);

        var from = input.From ?? throw Failure("from", "from is required.");
        var to = input.To ?? throw Failure("to", "to is required.");

        // Performance-report R10: by the platform's clock, the last day whose prices are final.
        var lastFinal = ValuationRules.LastFinalDay(today);
        var lastFinalText = lastFinal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (to > lastFinal)
            throw Failure("to", $"to must be on or before {lastFinalText}, the last day whose prices are final.");

        if (from > lastFinal)
            throw Failure("from", $"from must be on or before {lastFinalText}, the last day whose prices are final.");

        if (from > to)
            throw Failure("from", "from must be on or before to.");

        if (to.DayNumber - from.DayNumber + 1 > MaxDays)
            throw Failure("from", TooLongMessage);

        return new FundsUnderManagementBinding(from, to, JsonSerializer.Serialize(new Snapshot(from, to), Options));
    }

    /// <summary>R26: the stored parameters of a schedule, <c>{ period }</c>.</summary>
    public static string BindSchedule(JsonElement parameters) =>
        JsonSerializer.Serialize(new ScheduleSnapshot(ReadSchedule(parameters).Name), Options);

    /// <summary>R26: the snapshot of a run on <paramref name="runDay"/>, with the first and the last day of its period
    /// (report-schedule-period R4). No check by the clock: the job makes it (R27).</summary>
    public static FundsUnderManagementBinding RunSnapshot(JsonElement scheduleParameters, DateOnly runDay)
    {
        var days = SchedulePeriods.Resolve(ReadSchedule(scheduleParameters).Period, runDay);
        return new FundsUnderManagementBinding(days.First, days.Last, JsonSerializer.Serialize(new Snapshot(days.First, days.Last), Options));
    }

    private static (string Name, SchedulePeriod Period) ReadSchedule(JsonElement parameters)
    {
        var input = Read(parameters);
        if (input.From is not null || input.To is not null)
            throw SchedulePeriodParameter.Failure(ScheduleDatesMessage);

        if (input.Period is not { } name)
            throw SchedulePeriodParameter.Failure(PeriodRequiredMessage);

        return (name, SchedulePeriodParameter.Parse(name));
    }

    private static Input Read(JsonElement parameters)
    {
        try
        {
            return parameters.Deserialize<Input>(Options) ?? throw Invalid();
        }
        catch (JsonException exception) when (exception.Message.Contains("could not be mapped", StringComparison.OrdinalIgnoreCase))
        {
            throw Failure("parameters", "unknown field.");
        }
        catch (JsonException)
        {
            throw Invalid();
        }
    }

    private static ValidationException Invalid() => Failure("parameters", "parameters are not valid.");

    private static ValidationException Failure(string key, string message) => new([new ValidationFailure(key, message)]);

    private sealed record Snapshot(DateOnly From, DateOnly To);

    private sealed record ScheduleSnapshot(string Period);

    private sealed class Input
    {
        public string? Period { get; set; }

        public DateOnly? From { get; set; }

        public DateOnly? To { get; set; }
    }
}

/// <summary>The bound period of the report and the snapshot an execution stores.</summary>
public sealed record FundsUnderManagementBinding(DateOnly From, DateOnly To, string SnapshotJson);
