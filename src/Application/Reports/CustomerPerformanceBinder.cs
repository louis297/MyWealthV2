using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The parameters <c>{ customerId, from?, to? }</c> of the performance report, with the checks of their form and of the
/// platform's clock (docs/features/performance-report.md R9, R10). The server knows no named period.
/// </summary>
public static class CustomerPerformanceBinder
{
    public const string Code = "customer-performance";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>Binds <paramref name="parameters"/>. <paramref name="today"/> is the platform's UTC date.</summary>
    public static CustomerPerformanceBinding Bind(JsonElement parameters, DateOnly today)
    {
        Input input;
        try
        {
            input = parameters.Deserialize<Input>(Options) ?? throw Invalid();
        }
        catch (JsonException exception) when (exception.Message.Contains("could not be mapped", StringComparison.OrdinalIgnoreCase))
        {
            throw Failure("parameters", "unknown field.");
        }
        catch (JsonException)
        {
            throw Invalid();
        }

        if (input.CustomerId is null || input.CustomerId == Guid.Empty)
            throw Failure("customerId", "customerId is required.");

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

        var snapshot = JsonSerializer.Serialize(new Snapshot(input.CustomerId.Value, input.From, input.To), Options);
        return new CustomerPerformanceBinding(input.CustomerId.Value, input.From, input.To, snapshot);
    }

    private static ValidationException Invalid() => Failure("parameters", "parameters are not valid.");

    private static ValidationException Failure(string key, string message) => new([new ValidationFailure(key, message)]);

    private sealed record Snapshot(Guid CustomerId, DateOnly? From, DateOnly? To);

    private sealed class Input
    {
        public Guid? CustomerId { get; set; }

        public DateOnly? From { get; set; }

        public DateOnly? To { get; set; }
    }
}

/// <summary>The bound parameters of the performance report and the snapshot that the execution stores.</summary>
public sealed record CustomerPerformanceBinding(Guid CustomerId, DateOnly? From, DateOnly? To, string SnapshotJson);
