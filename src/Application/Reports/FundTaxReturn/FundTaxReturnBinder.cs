using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundTaxReturn;

/// <summary>The parameters of the Fund Tax Return Report (docs/features/fund-tax-statements.md R40): <c>{ managedFundId, taxYear }</c> on a
/// request and in the snapshot of an execution.</summary>
public static class FundTaxReturnBinder
{
    public const string Code = "fund-tax-return-report";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict
    };

    public static (Guid ManagedFundId, int TaxYear) Bind(JsonElement parameters)
    {
        var input = Read(parameters);
        return (input.ManagedFundId ?? throw Failure("managedFundId", "managedFundId is required."),
            input.TaxYear ?? throw Failure("taxYear", "taxYear is required."));
    }

    public static string Snapshot(Guid managedFundId, int taxYear) => JsonSerializer.Serialize(new { managedFundId, taxYear });

    public static ValidationException FundNotFound() => Failure("managedFundId", "The managed fund was not found.");

    public static ValidationException NothingApplied(int taxYear) => Failure("taxYear", $"No quarter of tax year {taxYear} is applied for this fund.");

    private static ValidationException Failure(string key, string message) => new([new ValidationFailure(key, message)]);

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
        public Guid? ManagedFundId { get; init; }

        public int? TaxYear { get; init; }
    }
}
