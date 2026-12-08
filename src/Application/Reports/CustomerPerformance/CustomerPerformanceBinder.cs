using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustomerPerformance;

/// <summary>
/// The parameters <c>{ customerId, from?, to? }</c> of the performance report, with the checks of their form and of the
/// platform's clock (docs/features/performance-report.md R9, R10). A request by hand names no period; a schedule names a
/// schedule period and no date (docs/features/report-schedule-period.md R8, R14).
/// </summary>
public static class CustomerPerformanceBinder
{
    public const string Code = "customer-performance";

    public const string NoCustodialAccountMessage = "A performance report is made for a customer with an account held on the platform.";

    public const string NotValuedMessage = "The accounts of this customer have not been valued yet.";

    public const string PeriodRequiredMessage = "period is required.";

    public const string ScheduleDatesMessage = "A schedule of this report takes period, not from and to.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>
    /// Binds the parameters of a request by hand or the snapshot of an execution. <paramref name="today"/> is the
    /// platform's UTC date.
    /// </summary>
    public static CustomerPerformanceBinding Bind(JsonElement parameters, DateOnly today)
    {
        var input = Read(parameters);
        var customerId = RequireCustomer(input);

        // Report-schedule-period R8: a request by hand names its dates, never a schedule period.
        SchedulePeriodParameter.RefuseOnRequest(input.Period);

        // R10: by the platform's clock, the last day whose prices are final (valuation-run R4).
        var lastFinal = ValuationRules.LastFinalDay(today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (input.To > ValuationRules.LastFinalDay(today))
            throw Failure("to", $"to must be on or before {lastFinal}, the last day whose prices are final.");

        if (input.From > ValuationRules.LastFinalDay(today))
            throw Failure("from", $"from must be on or before {lastFinal}, the last day whose prices are final.");

        if (input.From > input.To)
            throw Failure("from", "from must be on or before to.");

        if (input is { From: { } from, To: { } to } && to.DayNumber - from.DayNumber + 1 > AccountPerformance.MaxDays)
            throw Failure("from", AccountPerformance.TooLongMessage);

        var snapshot = JsonSerializer.Serialize(new Snapshot(customerId, input.From, input.To), Options);
        return new CustomerPerformanceBinding(customerId, input.From, input.To, snapshot);
    }

    /// <summary>
    /// Report-schedule-period R14: the parameters of a schedule, <c>customerId</c> and a schedule period, both required.
    /// The snapshot is <c>{ customerId, period }</c>.
    /// </summary>
    public static CustomerPerformanceScheduleBinding BindSchedule(JsonElement parameters)
    {
        var input = Read(parameters);
        var customerId = RequireCustomer(input);
        if (input.From is not null || input.To is not null)
            throw SchedulePeriodParameter.Failure(ScheduleDatesMessage);

        if (input.Period is not { } name)
            throw SchedulePeriodParameter.Failure(PeriodRequiredMessage);

        var period = SchedulePeriodParameter.Parse(name);
        var snapshot = JsonSerializer.Serialize(new ScheduleSnapshot(customerId, name), Options);
        return new CustomerPerformanceScheduleBinding(customerId, period, snapshot);
    }

    /// <summary>
    /// Report-schedule-period R17: the snapshot of a run of <paramref name="schedule"/> on <paramref name="runDay"/>,
    /// <c>{ customerId, from, to }</c> with the first and the last day of the period.
    /// </summary>
    public static string RunSnapshot(CustomerPerformanceScheduleBinding schedule, DateOnly runDay)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var days = SchedulePeriods.Resolve(schedule.Period, runDay);
        return JsonSerializer.Serialize(new Snapshot(schedule.CustomerId, days.First, days.Last), Options);
    }

    /// <summary>
    /// R11: the period checked against the Customer. A Customer with no Custodial account or not valued yet is refused at
    /// <c>customerId</c>; a period the read refuses, at <c>from</c> or <c>to</c> with the message of the read.
    /// </summary>
    public static void EnsurePeriod(CustomerPeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);
        switch (period.Status)
        {
            case CustomerPerformanceStatus.NoCustodialAccount:
                throw Failure("customerId", NoCustodialAccountMessage);
            case CustomerPerformanceStatus.NotValued:
                throw Failure("customerId", NotValuedMessage);
        }

        if (period.Refusal is { } refusal)
            throw Failure(refusal.Field == "To" ? "to" : "from", refusal.Message);
    }

    /// <summary>
    /// Report-schedule-period R14: a schedule names a Customer with an account held on the platform. A Customer whose
    /// accounts are not valued yet is accepted: the first run after they are valued makes the first report.
    /// </summary>
    public static void EnsureSchedulable(CustomerPeriod period)
    {
        ArgumentNullException.ThrowIfNull(period);
        if (period.Status == CustomerPerformanceStatus.NoCustodialAccount)
            throw Failure("customerId", NoCustodialAccountMessage);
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

    private static Guid RequireCustomer(Input input) =>
        input.CustomerId is { } customerId && customerId != Guid.Empty
            ? customerId
            : throw Failure("customerId", "customerId is required.");

    private static ValidationException Invalid() => Failure("parameters", "parameters are not valid.");

    private static ValidationException Failure(string key, string message) => new([new ValidationFailure(key, message)]);

    private sealed record Snapshot(Guid CustomerId, DateOnly? From, DateOnly? To);

    private sealed record ScheduleSnapshot(Guid CustomerId, string Period);

    private sealed class Input
    {
        public Guid? CustomerId { get; set; }

        public string? Period { get; set; }

        public DateOnly? From { get; set; }

        public DateOnly? To { get; set; }
    }
}

/// <summary>The bound parameters of the performance report and the snapshot that the execution stores.</summary>
public sealed record CustomerPerformanceBinding(Guid CustomerId, DateOnly? From, DateOnly? To, string SnapshotJson);

/// <summary>The bound parameters of a Performance Report schedule and the snapshot that the schedule stores.</summary>
public sealed record CustomerPerformanceScheduleBinding(Guid CustomerId, SchedulePeriod Period, string SnapshotJson);
