using MyWealthV2.Application.FactFinds;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>
/// Goal-projections R26, R32: a projection with what a person named for it and what the platform worked out from that. The answer
/// of the preview and an entry of an advice record. <see cref="Result"/> is <c>null</c> exactly when <see cref="Missing"/> names
/// something (R29). An estimate: nothing here says that a goal will be reached (R43).
/// </summary>
public sealed record GoalProjectionDto(
    GoalProjectionGoalDto Goal,
    string Currency,
    IReadOnlyList<GoalProjectionAccountDto> Accounts,
    decimal? OtherAmount,
    decimal? ContributionPerYear,
    string ReturnProfile,
    int? SpendingYears,
    IReadOnlyList<string> Missing,
    GoalProjectionResultDto? Result)
{
    /// <summary>R31, R32: a projection of a record that was given, as the give kept it, with what the version of the fact find
    /// that the record keeps says of the goal, and the ids and names of the accounts of the moment.</summary>
    internal static GoalProjectionDto Kept(
        AdviceProjection row, FactFindGoalStatement goal, IReadOnlyDictionary<int, (Guid Id, string Name)> accounts) => new(
        GoalProjectionGoalDto.From(goal.Goal.PublicId, goal),
        row.Currency,
        GoalProjectionAccountDto.InOrder(row.Accounts.Select(account => new GoalProjectionAccountDto(
            accounts[account.AccountId].Id, accounts[account.AccountId].Name, account.Value!.Value, account.Complete!.Value))),
        row.OtherAmount,
        row.ContributionPerYear,
        row.ReturnProfile,
        row.SpendingYears,
        [],
        GoalProjectionResultDto.Kept(row));
}

/// <summary>R11: the goal as the fact find has it. <see cref="Name"/> is <c>null</c> when no version of the fact find names the
/// goal any more.</summary>
public sealed record GoalProjectionGoalDto(Guid Id, string? Name, FactFindAmountDto? Amount, DateOnly? TargetDate)
{
    internal static GoalProjectionGoalDto From(Guid id, FactFindGoalStatement? statement) => new(
        id,
        statement?.Name,
        statement?.Amount is { } amount ? new FactFindAmountDto(amount.Amount, amount.Currency) : null,
        statement?.TargetDate);
}

/// <summary>R13: an account that counts, with its value of the day. <see cref="Complete"/> is false when the value leaves out a
/// holding that could not be valued.</summary>
public sealed record GoalProjectionAccountDto(Guid Id, string Name, decimal Value, bool Complete)
{
    /// <summary>By name: a projection keeps no order of its accounts.</summary>
    internal static IReadOnlyList<GoalProjectionAccountDto> InOrder(IEnumerable<GoalProjectionAccountDto> accounts) =>
        accounts.OrderBy(account => account.Name, StringComparer.Ordinal).ThenBy(account => account.Id).ToList();
}

/// <summary>R19 to R23: the figures. <see cref="Projected"/> and <see cref="Weekly"/> are in the money of
/// <see cref="AsOf"/>.</summary>
public sealed record GoalProjectionResultDto(
    DateOnly AsOf,
    int Years,
    decimal StartingAmount,
    bool StartingComplete,
    GoalProjectionAssumptionsDto Assumptions,
    decimal Projected,
    string Comparison,
    decimal? Difference,
    decimal? Weekly)
{
    internal static GoalProjectionResultDto From(GoalProjectionResult result) => new(
        result.AsOf,
        result.Years,
        result.StartingAmount,
        result.StartingComplete,
        new GoalProjectionAssumptionsDto(
            result.Assumptions.Number,
            result.Assumptions.Basis,
            result.ReturnPercent,
            result.Assumptions.InflationPercent,
            result.Assumptions.ContributionGrowthPercent,
            result.Assumptions.SpendingReturnPercent),
        result.Projected,
        result.Comparison.ToString(),
        result.Difference,
        result.Weekly);

    internal static GoalProjectionResultDto Kept(AdviceProjection row) => new(
        row.AsOf!.Value,
        row.Years!.Value,
        row.StartingAmount!.Value,
        row.StartingComplete!.Value,
        new GoalProjectionAssumptionsDto(
            row.AssumptionsVersion!.Number,
            row.AssumptionsVersion.Basis,
            row.ReturnPercent!.Value,
            row.InflationPercent!.Value,
            row.ContributionGrowthPercent!.Value,
            row.SpendingReturnPercent!.Value),
        row.Projected!.Value,
        row.Comparison!.Value.ToString(),
        row.Difference,
        row.Weekly);
}

/// <summary>R31: the version of the firm's assumptions and the four percentages a year that were used.</summary>
public sealed record GoalProjectionAssumptionsDto(
    int Version,
    string? Basis,
    decimal ReturnPercent,
    decimal InflationPercent,
    decimal ContributionGrowthPercent,
    decimal SpendingReturnPercent);
