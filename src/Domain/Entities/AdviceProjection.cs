using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Goal-projections R27: a projection of an advice record, the inputs that a person named for one goal. It has no id of its own:
/// the goal says which it is. While the record is in preparation it holds no figure (R29), and a save writes the rows of a
/// record again. The give keeps the figures with what they were worked out from (R31).
/// </summary>
public class AdviceProjection : BaseAuditableEntity, IGoalProjectionTerms
{
    private readonly List<AdviceProjectionAccount> _accounts = [];

    private AdviceProjection()
    {
    }

    public int TenantId { get; private set; }

    public int AdviceRecordId { get; private set; }

    /// <summary>The place in the order sent, from 0.</summary>
    public int Position { get; private set; }

    public int GoalId { get; private set; }

    public string Currency { get; private set; } = null!;

    public decimal? OtherAmount { get; private set; }

    public decimal? ContributionPerYear { get; private set; }

    /// <summary>R16: the risk profile whose return is assumed, as the version of the assumptions wrote it at the save.</summary>
    public string ReturnProfile { get; private set; } = null!;

    public int? SpendingYears { get; private set; }

    /// <summary>R31: the UTC day of the give. It and what follows, to <see cref="Weekly"/>, are what the give keeps: null before
    /// it and never changed after it.</summary>
    public DateOnly? AsOf { get; private set; }

    public int? Years { get; private set; }

    public int? AssumptionsVersionId { get; private set; }

    /// <summary>The version of the firm's assumptions that was used, with its number and its basis.</summary>
    public ProjectionAssumptionsVersion? AssumptionsVersion { get; private set; }

    public decimal? ReturnPercent { get; private set; }

    public decimal? InflationPercent { get; private set; }

    public decimal? ContributionGrowthPercent { get; private set; }

    public decimal? SpendingReturnPercent { get; private set; }

    public decimal? StartingAmount { get; private set; }

    public bool? StartingComplete { get; private set; }

    /// <summary>R21: in the money of <see cref="AsOf"/>.</summary>
    public decimal? Projected { get; private set; }

    public ProjectionComparison? Comparison { get; private set; }

    public decimal? Difference { get; private set; }

    /// <summary>R22: null also after the give when no years of spending were named.</summary>
    public decimal? Weekly { get; private set; }

    /// <summary>R13: the accounts that count, in no order.</summary>
    public IReadOnlyList<AdviceProjectionAccount> Accounts => _accounts;

    /// <summary>R31: keeps the figures of <paramref name="basis"/> with what they were worked out from.</summary>
    internal void Keep(AdviceProjectionBasis basis)
    {
        var result = basis.Outcome.Result!;
        AsOf = result.AsOf;
        Years = result.Years;
        AssumptionsVersion = result.Assumptions;
        ReturnPercent = result.ReturnPercent;
        InflationPercent = result.Assumptions.InflationPercent;
        ContributionGrowthPercent = result.Assumptions.ContributionGrowthPercent;
        SpendingReturnPercent = result.Assumptions.SpendingReturnPercent;
        StartingAmount = result.StartingAmount;
        StartingComplete = result.StartingComplete;
        Projected = result.Projected;
        Comparison = result.Comparison;
        Difference = result.Difference;
        Weekly = result.Weekly;
        foreach (var account in _accounts)
        {
            account.Keep(basis.Accounts[account.AccountId]);
        }
    }

    /// <summary>R27: takes inputs that <see cref="AdviceRecordContent.Refusals"/> found to be storable and whose
    /// names <paramref name="references"/> holds.</summary>
    internal static AdviceProjection Create(
        AdviceRecord record, int position, GoalProjectionInputs inputs, GoalProjectionReferences references)
    {
        var projection = new AdviceProjection
        {
            TenantId = record.TenantId,
            Position = position,
            GoalId = references.Goals[inputs.GoalId!.Value],
            Currency = inputs.Currency!,
            OtherAmount = inputs.OtherAmount,
            ContributionPerYear = inputs.ContributionPerYear,
            ReturnProfile = references.Assumptions.ReturnFor(inputs.ReturnProfile)!.ProfileName,
            SpendingYears = inputs.SpendingYears
        };
        projection._accounts.AddRange(
            inputs.AccountIds.Select(account => AdviceProjectionAccount.Create(record, references.Accounts[account])));
        return projection;
    }
}
