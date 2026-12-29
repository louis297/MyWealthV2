using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Domain.ManagedFunds;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

/// <summary>The parameters of a report of a managed fund and a quarter end, the Fund Update (docs/features/fund-update.md R32) and the Limit
/// Breach Report (docs/features/fund-limits.md R27): <c>{ managedFundId, quarterEnd }</c> on a request and in the snapshot of an
/// execution.</summary>
internal static class FundQuarterParameters
{
    private const string DateFormat = "yyyy-MM-dd";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict
    };

    public static (Guid ManagedFundId, DateOnly QuarterEnd) Bind(JsonElement parameters)
    {
        var input = Read(parameters);
        var fundId = input.ManagedFundId ?? throw Failure("managedFundId", "managedFundId is required.");
        if (string.IsNullOrEmpty(input.QuarterEnd))
        {
            throw Failure("quarterEnd", "quarterEnd is required.");
        }

        if (!DateOnly.TryParseExact(input.QuarterEnd, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var quarterEnd))
        {
            throw Failure("quarterEnd", $"quarterEnd must be a date ({DateFormat}).");
        }

        return FundUpdateQuarter.IsQuarterEnd(quarterEnd)
            ? (fundId, quarterEnd)
            : throw Failure("quarterEnd", "quarterEnd must be 31 March, 30 June, 30 September or 31 December.");
    }

    public static string Snapshot(Guid managedFundId, DateOnly quarterEnd) => JsonSerializer.Serialize(new { managedFundId, quarterEnd = Text(quarterEnd) });

    public static ValidationException FundNotFound() => Failure("managedFundId", "The managed fund was not found.");

    /// <summary>The refusal of a quarter that has not ended on <paramref name="today"/>; <c>null</c> for one that has.</summary>
    public static ValidationException? NotEnded(DateOnly quarterEnd, DateOnly today) =>
        quarterEnd > today ? OfQuarter($"The quarter to {Text(quarterEnd)} has not ended.") : null;

    /// <summary>400 <c>errors.quarterEnd</c>.</summary>
    public static ValidationException OfQuarter(string message) => Failure("quarterEnd", message);

    public static string Text(DateOnly day) => day.ToString(DateFormat, CultureInfo.InvariantCulture);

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

        public string? QuarterEnd { get; init; }
    }
}
