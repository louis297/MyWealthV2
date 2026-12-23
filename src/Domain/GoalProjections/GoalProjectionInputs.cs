namespace MyWealthV2.Domain.GoalProjections;

/// <summary>
/// Goal-projections R11 to R18: what a person names for a projection, as it was sent: the goal, the currency, the accounts that
/// count, other money, what is added each year, the risk profile whose return is assumed and the years of spending. The platform
/// chooses none of them (R3).
/// </summary>
public sealed class GoalProjectionInputs(
    Guid? goalId,
    string? currency,
    IReadOnlyList<Guid> accountIds,
    decimal? otherAmount,
    decimal? contributionPerYear,
    string? returnProfile,
    int? spendingYears)
{
    public Guid? GoalId { get; } = goalId;

    public string? Currency { get; } = currency;

    public IReadOnlyList<Guid> AccountIds { get; } = accountIds;

    /// <summary>R14: money that counts and is in none of the accounts.</summary>
    public decimal? OtherAmount { get; } = otherAmount;

    /// <summary>R15: what the Customer adds towards this goal in a year, in the money of today.</summary>
    public decimal? ContributionPerYear { get; } = contributionPerYear;

    public string? ReturnProfile { get; } = returnProfile;

    /// <summary>R17: over how many years the sum is spent, for a weekly amount.</summary>
    public int? SpendingYears { get; } = spendingYears;
}
