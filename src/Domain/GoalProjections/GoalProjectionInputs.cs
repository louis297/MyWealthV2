using MyWealthV2.Domain.FactFinds;

namespace MyWealthV2.Domain.GoalProjections;

/// <summary>
/// Goal-projections R11 to R18: what a person names for a projection, as it was sent: the goal, the currency, the accounts that
/// count, other money, what is added each year, the risk profile whose return is assumed and the years of spending. The platform
/// chooses none of them (R3). <see cref="Refusals"/> says what cannot be taken. The same shape is the body of the preview and an
/// entry of an advice record.
/// </summary>
public sealed class GoalProjectionInputs(
    Guid? goalId,
    string? currency,
    IReadOnlyList<Guid> accountIds,
    decimal? otherAmount,
    decimal? contributionPerYear,
    string? returnProfile,
    int? spendingYears) : IGoalProjectionTerms
{
    /// <summary>R13: the accounts a projection counts at most.</summary>
    public const int MaxAccounts = 20;

    /// <summary>R17.</summary>
    public const int MaxSpendingYears = 60;

    /// <summary>The key of <see cref="NothingMessage"/>, which is about the projection and not about one input.</summary>
    public const string ProjectionField = "Projection";

    public const string GoalMessage = "GoalId of a projection is required and must be a goal of the customer's fact find.";

    public const string CurrencyMessage = "Currency of a projection is required and must be an enabled currency of the catalog.";

    public const string AccountsMessage =
        "AccountIds of a projection must be at most 20 open accounts of the customer in the currency of the projection, each at most once.";

    public const string OtherAmountMessage =
        "OtherAmount of a projection must be 0 or more and below 1,000,000,000,000, with at most 4 decimal places.";

    public const string ContributionMessage =
        "ContributionPerYear of a projection must be 0 or more and below 1,000,000,000,000, with at most 4 decimal places.";

    public const string ReturnProfileMessage =
        "ReturnProfile of a projection is required and must be a risk profile for which the firm's current assumptions give a return.";

    public const string SpendingYearsMessage = "SpendingYears of a projection must be a whole number from 1 to 60.";

    public const string NothingMessage =
        "A projection must name an account, an OtherAmount above 0 or a ContributionPerYear above 0.";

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

    /// <summary>R12 to R18: everything about the shape that cannot be taken, each key once; empty when it can. Whether an id is
    /// of this Customer, whether a currency is enabled and whether a profile has a return is the caller's.</summary>
    public IReadOnlyList<GoalProjectionRefusal> Refusals()
    {
        var refusals = new List<GoalProjectionRefusal>();
        AddIf(GoalId is null, nameof(GoalId), GoalMessage);
        AddIf(ProjectionAssumptionsContent.Normalise(Currency) is null, nameof(Currency), CurrencyMessage);
        AddIf(
            AccountIds.Count > MaxAccounts || AccountIds.Distinct().Count() != AccountIds.Count, nameof(AccountIds), AccountsMessage);
        AddIf(!IsAmount(OtherAmount), nameof(OtherAmount), OtherAmountMessage);
        AddIf(!IsAmount(ContributionPerYear), nameof(ContributionPerYear), ContributionMessage);
        AddIf(ProjectionAssumptionsContent.Normalise(ReturnProfile) is null, nameof(ReturnProfile), ReturnProfileMessage);
        AddIf(SpendingYears is < 1 or > MaxSpendingYears, nameof(SpendingYears), SpendingYearsMessage);
        AddIf(
            AccountIds.Count == 0 && OtherAmount is null or 0m && ContributionPerYear is null or 0m, ProjectionField, NothingMessage);
        return refusals;

        void AddIf(bool refused, string field, string message)
        {
            if (refused)
            {
                refusals.Add(new GoalProjectionRefusal(field, message));
            }
        }
    }

    /// <summary>R14, R15: none, or 0 or more, below the limit, with at most 4 decimal places.</summary>
    private static bool IsAmount(decimal? sent) =>
        sent is not { } amount || (amount >= 0m && amount < FactFindContent.AmountLimit && amount == decimal.Round(amount, 4));
}
