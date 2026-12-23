using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Goal-projections R27: a projection of an advice record, the inputs that a person named for one goal. It has no id of its own:
/// the goal says which it is. While the record is in preparation it holds no figure (R29). A save writes the rows of a record
/// again.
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

    /// <summary>R13: the accounts that count, in no order.</summary>
    public IReadOnlyList<AdviceProjectionAccount> Accounts => _accounts;

    /// <summary>R27: takes inputs that <see cref="AdviceRecords.AdviceRecordContent.Refusals"/> found to be storable and whose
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
