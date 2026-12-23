using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.GoalProjections;

/// <summary>
/// Goal-projections R19 to R24: works a projection out by the formulas of clauses 6 and 7 of Schedule 7A of the Financial Markets
/// Conduct Regulations 2014. The preview, the read of an advice record in preparation and the give call it, so that the three
/// never disagree. A pure function: no clock and no store.
/// </summary>
public static class GoalProjection
{
    public const int MinYears = 1;

    public const int MaxYears = 100;

    /// <summary>R21, clause 6(1): the step of the sum.</summary>
    private const decimal ProjectedStep = 1_000m;

    /// <summary>R22, clause 7(1): the step of the weekly amount.</summary>
    private const decimal WeeklyStep = 10m;

    /// <summary>Clause 7(2): the part of a year that a week is.</summary>
    private const decimal WeekOfAYear = 7m / 365.25m;

    /// <summary>R19: the whole months from <paramref name="asOf"/> to <paramref name="targetDate"/>, rounded to whole years, a
    /// half rounded up.</summary>
    public static int Years(DateOnly asOf, DateOnly targetDate)
    {
        var months = (targetDate.Year - asOf.Year) * 12 + targetDate.Month - asOf.Month;
        if (asOf.AddMonths(months) > targetDate)
        {
            months--;
        }

        return (months + 6) / 12;
    }

    /// <summary>R19 to R23, R29: the figures, or what stops them. <paramref name="goal"/> is null when the working version of the
    /// fact find does not name it.</summary>
    public static GoalProjectionOutcome WorkOut(
        GoalProjectionInputs inputs,
        ProjectedGoal? goal,
        IReadOnlyList<ProjectedAccount> accounts,
        ProjectionAssumptionsVersion assumptions,
        DateOnly asOf)
    {
        int? years = goal?.TargetDate is { } targetDate && Years(asOf, targetDate) is var whole and >= MinYears and <= MaxYears
            ? whole
            : null;
        var assumedReturn = assumptions.ReturnFor(inputs.ReturnProfile);
        var startingAmount = accounts.Sum(account => account.Value) + (inputs.OtherAmount ?? 0m);

        var missing = new List<ProjectionGap>();
        AddIf(goal is null, ProjectionGap.Goal);
        AddIf(goal is not null && years is null, ProjectionGap.TargetDate);
        AddIf(accounts.Any(account => !account.IsOpen), ProjectionGap.Account);
        AddIf(assumedReturn is null, ProjectionGap.Return);
        AddIf(startingAmount < 0m, ProjectionGap.StartingAmount);
        if (missing.Count > 0)
        {
            return new GoalProjectionOutcome(missing, null);
        }

        var inTodaysMoney = InTodaysMoney(
            startingAmount,
            inputs.ContributionPerYear ?? 0m,
            assumedReturn!.ReturnPercent / 100m,
            assumptions.ContributionGrowthPercent / 100m,
            assumptions.InflationPercent / 100m,
            years!.Value);
        var projected = ToNearest(inTodaysMoney, ProjectedStep);
        var comparison = Compare(projected, goal!, inputs.Currency);
        return new GoalProjectionOutcome([], new GoalProjectionResult(
            asOf,
            years.Value,
            startingAmount,
            accounts.All(account => account.Complete),
            assumptions,
            assumedReturn.ReturnPercent,
            projected,
            comparison,
            comparison is ProjectionComparison.Reaches or ProjectionComparison.Short ? projected - goal!.Amount : null,
            inputs.SpendingYears is { } spendingYears
                ? ToNearest(
                    WeeklyAmount(
                        inTodaysMoney, assumptions.SpendingReturnPercent / 100m, assumptions.InflationPercent / 100m, spendingYears),
                    WeeklyStep)
                : null));

        void AddIf(bool isMissing, ProjectionGap gap)
        {
            if (isMissing)
            {
                missing.Add(gap);
            }
        }
    }

    /// <summary>R20, R21, clause 6(2) and (3): the sum on the goal's day, taken back to the money of today. <paramref name="m"/>
    /// is added at the end of the first year, and an amount <paramref name="k"/> higher at the end of each year after it.</summary>
    private static decimal InTodaysMoney(decimal p, decimal m, decimal g, decimal k, decimal d, int n)
    {
        var added = g == k
            ? m * n * Power(1m + g, n - 1)
            : m * (Power(1m + g, n) - Power(1m + k, n)) / (g - k);
        return (added + p * Power(1m + g, n)) / Power(1m + d, n);
    }

    /// <summary>R22, clause 7(2): what <paramref name="b"/> pays a week in today's money when it is spent to nothing over
    /// <paramref name="n"/> years, while it earns <paramref name="h"/> and prices rise by <paramref name="d"/>.</summary>
    private static decimal WeeklyAmount(decimal b, decimal h, decimal d, int n) => h == d
        ? b / n * WeekOfAYear
        : b * WeekOfAYear * ((h - d) * Power(1m + h, n - 1) * SquareRoot(1m + h))
          / (SquareRoot(1m + d) * (Power(1m + h, n) - Power(1m + d, n)));

    /// <summary>R23.</summary>
    private static ProjectionComparison Compare(decimal projected, ProjectedGoal goal, string? currency)
    {
        if (goal.Amount is not { } amount)
        {
            return ProjectionComparison.NoAmount;
        }

        if (!string.Equals(goal.Currency, currency, StringComparison.OrdinalIgnoreCase))
        {
            return ProjectionComparison.OtherCurrency;
        }

        return projected >= amount ? ProjectionComparison.Reaches : ProjectionComparison.Short;
    }

    /// <summary>Clause 5: a midpoint goes up. The value is never below 0.</summary>
    private static decimal ToNearest(decimal value, decimal step) =>
        decimal.Round(value / step, 0, MidpointRounding.AwayFromZero) * step;

    /// <summary>R24: a whole power by multiplication.</summary>
    private static decimal Power(decimal value, int exponent)
    {
        var power = 1m;
        for (var i = 0; i < exponent; i++)
        {
            power *= value;
        }

        return power;
    }

    /// <summary>R24: a square root to the precision of the decimal type, for a value from 1 to 1.2, by Newton's method: each step
    /// doubles the digits that are right.</summary>
    private static decimal SquareRoot(decimal value)
    {
        var root = (1m + value) / 2m;
        for (var i = 0; i < 6; i++)
        {
            root = (root + value / root) / 2m;
        }

        return root;
    }
}
