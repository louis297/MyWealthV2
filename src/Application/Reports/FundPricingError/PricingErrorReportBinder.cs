using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundPricingError;

/// <summary>The parameters of the Pricing Error Report (docs/features/fund-pricing-errors.md R39): <c>{ pricingErrorId }</c> on a request
/// and in the snapshot of an execution.</summary>
public static class PricingErrorReportBinder
{
    public const string Code = "pricing-error-report";

    public const string Field = "pricingErrorId";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static Guid Bind(JsonElement parameters) => Read(parameters).PricingErrorId ?? throw Failure(Field, "pricingErrorId is required.");

    public static string Snapshot(Guid pricingErrorId) => JsonSerializer.Serialize(new { pricingErrorId });

    public static ValidationException Failure(string key, string message) => new([new ValidationFailure(key, message)]);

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

    private sealed class Input
    {
        public Guid? PricingErrorId { get; init; }
    }
}
