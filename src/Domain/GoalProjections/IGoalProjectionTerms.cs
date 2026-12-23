namespace MyWealthV2.Domain.GoalProjections;

/// <summary>What the formulas read of the inputs of a projection beside the goal and the values of the accounts
/// (goal-projections R20 to R23): the same for inputs as they were sent and for a projection of an advice record.</summary>
public interface IGoalProjectionTerms
{
    string? Currency { get; }

    decimal? OtherAmount { get; }

    decimal? ContributionPerYear { get; }

    string? ReturnProfile { get; }

    int? SpendingYears { get; }
}
