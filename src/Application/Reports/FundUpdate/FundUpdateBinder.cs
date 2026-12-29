using System.Text.Json;
using MyWealthV2.Domain.ManagedFunds;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>The parameters of the Fund Update (docs/features/fund-update.md R32): <c>{ managedFundId, quarterEnd }</c> on a request and in
/// the snapshot of an execution, and what refuses a quarter end that cannot be printed.</summary>
public static class FundUpdateBinder
{
    public const string Code = "fund-update";

    public static (Guid ManagedFundId, DateOnly QuarterEnd) Bind(JsonElement parameters) => FundQuarterParameters.Bind(parameters);

    public static string Snapshot(Guid managedFundId, DateOnly quarterEnd) => FundQuarterParameters.Snapshot(managedFundId, quarterEnd);

    public static ValidationException FundNotFound() => FundQuarterParameters.FundNotFound();

    /// <summary>R16, R32: the refusal of a quarter end that has not come, or that is not ready; <c>null</c> when it can be printed.</summary>
    internal static ValidationException? Refusal(ManagedFunds.Updates.FundUpdateState state, DateOnly quarterEnd, DateOnly today)
    {
        var fund = state.Fund.Name;
        if (FundQuarterParameters.NotEnded(quarterEnd, today) is { } notEnded)
        {
            return notEnded;
        }

        if (!state.Fund.HasUnit || state.FirstPriceDay > quarterEnd)
        {
            return NoPrice();
        }

        return state.NotReady(quarterEnd) switch
        {
            null => null,
            FundUpdateNotReady.NoPrice => NoPrice(),
            FundUpdateNotReady.NotDealt => FundQuarterParameters.OfQuarter($"The dealing of {fund} is not done through {FundQuarterParameters.Text(quarterEnd)} yet."),
            _ => FundQuarterParameters.OfQuarter($"The income of {fund} is not attributed through {FundQuarterParameters.Text(quarterEnd)} yet.")
        };

        ValidationException NoPrice() => FundQuarterParameters.OfQuarter($"{fund} has no unit price on or before {FundQuarterParameters.Text(quarterEnd)}.");
    }
}
