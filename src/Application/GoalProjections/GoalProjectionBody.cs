using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>Goal-projections §4.3: the seven inputs of a projection as sent, the body of the preview and an entry of an advice
/// record. A class, not a record, so that no log line prints it (R41).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class GoalProjectionBody
{
    public Guid? GoalId { get; init; }

    public string? Currency { get; init; }

    public List<Guid>? AccountIds { get; init; }

    public decimal? OtherAmount { get; init; }

    public decimal? ContributionPerYear { get; init; }

    public string? ReturnProfile { get; init; }

    /// <summary>Takes a fraction, so that one is refused at its key.</summary>
    public decimal? SpendingYears { get; init; }

    /// <summary>The inputs as the domain takes them. A number of years that is no whole one is 0, which is refused.</summary>
    internal GoalProjectionInputs Inputs() => new(
        GoalId,
        ProjectionAssumptionsContent.Normalise(Currency)?.ToUpperInvariant(),
        AccountIds ?? [],
        OtherAmount,
        ContributionPerYear,
        ReturnProfile,
        SpendingYears is { } years
            ? years == decimal.Truncate(years) && years is >= 1 and <= GoalProjectionInputs.MaxSpendingYears ? (int)years : 0
            : null);
}

/// <summary>What the preview and the writes of an advice record refuse of the inputs before anything is read.</summary>
internal static class GoalProjectionInputChecks
{
    /// <summary>R12 to R18: the refusals of the shape, and a currency that is not enabled. The ids and the profile are looked up
    /// by the handler (<see cref="GoalProjectionReferenceReader"/>).</summary>
    public static IEnumerable<GoalProjectionRefusal> Refusals(GoalProjectionInputs inputs, ICurrencyCatalog catalog)
    {
        var refusals = inputs.Refusals().AsEnumerable();
        return inputs.Currency is { } code && !catalog.IsActive(code)
            ? refusals.Append(new GoalProjectionRefusal(nameof(inputs.Currency), GoalProjectionInputs.CurrencyMessage))
            : refusals;
    }
}
