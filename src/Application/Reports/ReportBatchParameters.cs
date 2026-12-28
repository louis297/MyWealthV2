using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The parameters of a report batch and of a schedule for every Customer (docs/features/report-batches.md R5, R8, R18,
/// R21), for the reports whose request names a Customer and two days: <c>{ from, to }</c> on a batch, both required,
/// checked by the platform's clock as a request by hand is; <c>{ period }</c> on a schedule for every Customer.
/// </summary>
public static class ReportBatchParameters
{
    public const string BatchCustomerMessage = "A batch names no customer.";

    public const string ScheduleCustomerMessage = "A schedule for every customer names no customer.";

    public const string PeriodRequiredMessage = "period is required.";

    public const string ScheduleDatesMessage = "A schedule of this report takes period, not from and to.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>R5: the parameters of a batch by hand; <paramref name="today"/> is the platform's UTC date.</summary>
    public static ReportBatchBinding Bind(JsonElement parameters, DateOnly today)
    {
        var input = Read(parameters);
        if (input.CustomerId is not null)
            throw Failure("customerId", BatchCustomerMessage);

        // Report-schedule-period R8: a batch by hand names its dates, never a schedule period.
        SchedulePeriodParameter.RefuseOnRequest(input.Period);

        var from = input.From ?? throw Failure("from", "from is required.");
        var to = input.To ?? throw Failure("to", "to is required.");

        // Customer-statement R5, performance-report R10: by the platform's clock, the last day whose prices are final.
        var lastFinal = ValuationRules.LastFinalDay(today);
        var lastFinalText = lastFinal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (to > lastFinal)
            throw Failure("to", $"to must be on or before {lastFinalText}, the last day whose prices are final.");

        if (from > lastFinal)
            throw Failure("from", $"from must be on or before {lastFinalText}, the last day whose prices are final.");

        if (from > to)
            throw Failure("from", "from must be on or before to.");

        if (to.DayNumber - from.DayNumber + 1 > AccountPerformance.MaxDays)
            throw Failure("from", AccountPerformance.TooLongMessage);

        return new ReportBatchBinding(from, to, JsonSerializer.Serialize(new BatchSnapshot(from, to), Options));
    }

    /// <summary>R18: the stored parameters of a schedule for every Customer, <c>{ period }</c>.</summary>
    public static string BindSchedule(JsonElement parameters) =>
        JsonSerializer.Serialize(new ScheduleSnapshot(ReadSchedule(parameters).Name), Options);

    /// <summary>R21: the snapshot of the batch of a run of a schedule for every Customer on <paramref name="runDay"/>,
    /// with the first and the last day of its period (report-schedule-period R4). No check by the clock.</summary>
    public static ReportBatchBinding RunSnapshot(JsonElement scheduleParameters, DateOnly runDay)
    {
        var days = SchedulePeriods.Resolve(ReadSchedule(scheduleParameters).Period, runDay);
        return new ReportBatchBinding(
            days.First, days.Last, JsonSerializer.Serialize(new BatchSnapshot(days.First, days.Last), Options));
    }

    /// <summary>R7: the two days of the snapshot of a batch.</summary>
    public static (DateOnly From, DateOnly To) Days(string batchSnapshotJson)
    {
        var batch = JsonSerializer.Deserialize<BatchSnapshot>(batchSnapshotJson, Options)
                    ?? throw new InvalidOperationException("The snapshot of a batch is empty.");
        return (batch.From, batch.To);
    }

    /// <summary>R8: the snapshot of the execution of one Customer, the one a request for that Customer would store.</summary>
    public static string ExecutionSnapshot(string batchSnapshotJson, Guid customerId)
    {
        var (from, to) = Days(batchSnapshotJson);
        return JsonSerializer.Serialize(new ExecutionSnapshotRow(customerId, from, to), Options);
    }

    private static (string Name, SchedulePeriod Period) ReadSchedule(JsonElement parameters)
    {
        var input = Read(parameters);
        if (input.CustomerId is not null)
            throw Failure("customerId", ScheduleCustomerMessage);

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

    private sealed record BatchSnapshot(DateOnly From, DateOnly To);

    private sealed record ScheduleSnapshot(string Period);

    private sealed record ExecutionSnapshotRow(Guid CustomerId, DateOnly From, DateOnly To);

    private sealed class Input
    {
        public Guid? CustomerId { get; set; }

        public string? Period { get; set; }

        public DateOnly? From { get; set; }

        public DateOnly? To { get; set; }
    }
}

/// <summary>The bound period of a batch and the snapshot the batch stores.</summary>
public sealed record ReportBatchBinding(DateOnly From, DateOnly To, string SnapshotJson);
