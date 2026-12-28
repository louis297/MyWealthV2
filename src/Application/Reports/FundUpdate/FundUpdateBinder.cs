using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Domain.ManagedFunds;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>The parameters of the Fund Update (docs/features/fund-update.md R32): <c>{ managedFundId, quarterEnd }</c> on a request and in
/// the snapshot of an execution, and what refuses a quarter end that cannot be printed.</summary>
public static class FundUpdateBinder
{
    public const string Code = "fund-update";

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

    /// <summary>R16, R32: the refusal of a quarter end that has not come, or that is not ready; <c>null</c> when it can be printed.</summary>
    internal static ValidationException? Refusal(ManagedFunds.Updates.FundUpdateState state, DateOnly quarterEnd, DateOnly today)
    {
        var fund = state.Fund.Name;
        if (quarterEnd > today)
        {
            return Failure("quarterEnd", $"The quarter to {Text(quarterEnd)} has not ended.");
        }

        if (!state.Fund.HasUnit || state.FirstPriceDay > quarterEnd)
        {
            return NoPrice();
        }

        return state.NotReady(quarterEnd) switch
        {
            null => null,
            FundUpdateNotReady.NoPrice => NoPrice(),
            FundUpdateNotReady.NotDealt => Failure("quarterEnd", $"The dealing of {fund} is not done through {Text(quarterEnd)} yet."),
            _ => Failure("quarterEnd", $"The income of {fund} is not attributed through {Text(quarterEnd)} yet.")
        };

        ValidationException NoPrice() => Failure("quarterEnd", $"{fund} has no unit price on or before {Text(quarterEnd)}.");
    }

    private static string Text(DateOnly day) => day.ToString(DateFormat, CultureInfo.InvariantCulture);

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
