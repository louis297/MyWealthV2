using System.Globalization;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.GoalProjections;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.GoalProjections;

/// <summary>Goal-projections R19 to R24 and R29, with the numbers of its §4.5, which were worked out by hand first.</summary>
public class GoalProjectionTests
{
    private static readonly DateOnly AsOf = new(2026, 12, 29);

    /// <summary>§4.5: the starting amount, what is added each year, the return, the growth of what is added, the years, the
    /// projected sum; then the return while it is spent, the years of spending and the weekly amount. Inflation is 2 %.</summary>
    [TestCase("50000", "6000", "4.5", "3.5", 25, "326000", "2.5", 25, "270", TestName = "Riley, Growth")]
    [TestCase("50000", "6000", "3.5", "3.5", 25, "281000", "2.5", 25, "230", TestName = "Riley, Balanced: the return equals the growth")]
    [TestCase("50000", "6000", "1.5", "3.5", 25, "211000", "2.5", 25, "170", TestName = "Riley, Defensive: the return is below the growth")]
    [TestCase("50000", "6000", "5.5", "3.5", 25, "381000", "2.5", 25, "310", TestName = "Riley, Aggressive")]
    [TestCase("50000", null, "4.5", "3.5", 25, "92000", "2.5", 25, "70", TestName = "Nothing added")]
    [TestCase("50000", "0", "4.5", "3.5", 25, "92000", "2.5", 25, "70", TestName = "An amount of 0 added")]
    [TestCase("50000", "8000", "4.5", "3.5", 25, "405000", "2.5", 25, "330", TestName = "More added")]
    [TestCase(null, "6000", "4.5", "3.5", 25, "235000", "2.5", null, null, TestName = "Nothing to start with")]
    [TestCase("20000", "5000", "2.5", "3.5", 1, "25000", "2.5", null, null, TestName = "One year")]
    [TestCase("12000", "3000", "2.5", "3.5", 3, "21000", "2.5", null, null, TestName = "Three years")]
    [TestCase("50000", "6000", "4.5", "3.5", 25, "326000", "2", 25, "250", TestName = "The return while spending equals inflation")]
    public void TheWorkedNumbers(
        string? other, string? added, string returned, string growth, int years, string projected, string whileSpent, int? spending,
        string? weekly)
    {
        var result = WorkOut(
            Inputs(Number(other), Number(added), spending),
            Assumptions(Number(returned)!.Value, inflation: 2m, growth: Number(growth)!.Value, whileSpent: Number(whileSpent)!.Value),
            years);

        (result.Projected, result.Weekly, result.Years).ShouldBe((Number(projected)!.Value, Number(weekly), years));
    }

    [Test]
    public void EveryRateAt0_AddsUpWhatIsPutIn()
    {
        var result = WorkOut(Inputs(50_000m, 6_000m, 25), Assumptions(0m, inflation: 0m, growth: 0m, whileSpent: 0m), 25);

        (result.Projected, result.Weekly).ShouldBe((200_000m, 150m));
    }

    /// <summary>R20, R22: the two formulas of the sum meet where the return equals the growth, and the two of the weekly amount
    /// where the return equals inflation.</summary>
    [Test]
    public void TheTwoFormulas_MeetAtTheirBoundary()
    {
        var at = WorkOut(Inputs(50_000m, 6_000m, 25), Assumptions(3.5m, whileSpent: 2m), 25);
        var above = WorkOut(Inputs(50_000m, 6_000m, 25), Assumptions(3.51m, whileSpent: 2.01m), 25);
        var below = WorkOut(Inputs(50_000m, 6_000m, 25), Assumptions(3.49m, whileSpent: 1.99m), 25);

        above.Projected.ShouldBeInRange(at.Projected, at.Projected + 1_000m);
        below.Projected.ShouldBeInRange(at.Projected - 1_000m, at.Projected);
        above.Weekly!.Value.ShouldBeInRange(at.Weekly!.Value, at.Weekly.Value + 10m);
        below.Weekly!.Value.ShouldBeInRange(at.Weekly.Value - 10m, at.Weekly.Value);
    }

    /// <summary>R21, R22: a midpoint goes up, for the sum and for the weekly amount, and each is rounded once.</summary>
    [TestCase("24499.9999", "24000")]
    [TestCase("24500", "25000")]
    [TestCase("25500", "26000")]
    [TestCase("499.9999", "0")]
    [TestCase("500", "1000")]
    public void AMidpoint_IsRoundedUp(string other, string projected) =>
        WorkOut(Inputs(Number(other)), Assumptions(0m, 0m, 0m, 0m), 1).Projected.ShouldBe(Number(projected)!.Value);

    /// <summary>R22: the weekly amount comes from the sum before its rounding. 499 a year is 9.56 a week; the sum itself is shown
    /// as 0.</summary>
    [Test]
    public void TheWeeklyAmount_ComesFromTheSumBeforeItsRounding()
    {
        var result = WorkOut(Inputs(499m, spending: 1), Assumptions(0m, 0m, 0m, 0m), 1);

        (result.Projected, result.Weekly).ShouldBe((0m, 10m));
    }

    /// <summary>R19 with the days of §4.5.</summary>
    [TestCase("2051-06-30", 25)]
    [TestCase("2051-06-29", 25)]
    [TestCase("2051-06-28", 24)]
    [TestCase("2027-06-29", 1)]
    [TestCase("2027-06-28", 0)]
    [TestCase("2127-06-28", 100)]
    [TestCase("2127-06-29", 101)]
    [TestCase("2026-12-29", 0)]
    [TestCase("2020-01-01", -6)]
    public void TheYears_AreTheWholeMonths_RoundedToWholeYears(string target, int years) =>
        GoalProjection.Years(AsOf, Day(target)).ShouldBe(years);

    /// <summary>R19: a whole month ends on the last day of a shorter one.</summary>
    [TestCase("2026-08-31", "2027-02-28", 1)]
    [TestCase("2026-08-31", "2027-02-27", 0)]
    [TestCase("2027-08-31", "2028-02-28", 0)]
    [TestCase("2027-08-31", "2028-02-29", 1)]
    public void AMonth_FromTheEndOfALongerOne(string asOf, string target, int years) =>
        GoalProjection.Years(Day(asOf), Day(target)).ShouldBe(years);

    [Test]
    public void TheStartingAmount_IsTheAccountsAndTheOtherMoney_AndIsCompleteWhenEveryValuationIs()
    {
        var assumptions = Assumptions(0m, 0m, 0m, 0m);

        var whole = GoalProjection.WorkOut(
            Inputs(1_000m), Goal(), [new(true, 61_240.15m, true), new(true, -240.15m, true)], assumptions, AsOf).Result.ShouldNotBeNull();
        var partial = GoalProjection.WorkOut(
            Inputs(), Goal(), [new(true, 61_240.15m, true), new(true, 10m, false)], assumptions, AsOf).Result.ShouldNotBeNull();
        var none = GoalProjection.WorkOut(Inputs(1_000m), Goal(), [], assumptions, AsOf).Result.ShouldNotBeNull();

        (whole.StartingAmount, whole.StartingComplete, whole.Projected).ShouldBe((62_000m, true, 62_000m));
        (partial.StartingAmount, partial.StartingComplete).ShouldBe((61_250.15m, false));
        (none.StartingAmount, none.StartingComplete).ShouldBe((1_000m, true));
    }

    [Test]
    public void TheResult_SaysTheDayTheYearsAndTheAssumptionsItUsed()
    {
        var assumptions = Assumptions(4.5m);

        var result = GoalProjection.WorkOut(Inputs(50_000m, profile: " growth "), Goal(), [], assumptions, AsOf).Result.ShouldNotBeNull();

        (result.AsOf, result.Years, result.ReturnPercent).ShouldBe((AsOf, 25, 4.5m));
        result.Assumptions.ShouldBeSameAs(assumptions);
        result.Weekly.ShouldBeNull();
    }

    /// <summary>R23: 92,000 beside the amount of the goal.</summary>
    [TestCase(null, null, ProjectionComparison.NoAmount, null)]
    [TestCase("90000", "AUD", ProjectionComparison.OtherCurrency, null)]
    [TestCase("90000", "NZD", ProjectionComparison.Reaches, "2000")]
    [TestCase("92000", "nzd", ProjectionComparison.Reaches, "0")]
    [TestCase("92000.01", "NZD", ProjectionComparison.Short, "-0.01")]
    [TestCase("400000", "NZD", ProjectionComparison.Short, "-308000")]
    public void TheComparison_IsOfTheRoundedSum_InOneCurrency(
        string? amount, string? currency, ProjectionComparison comparison, string? difference)
    {
        var goal = new ProjectedGoal(Number(amount), currency, new DateOnly(2051, 6, 30));

        var result = GoalProjection.WorkOut(Inputs(50_000m), goal, [], Assumptions(4.5m), AsOf).Result.ShouldNotBeNull();

        (result.Comparison, result.Difference).ShouldBe((comparison, Number(difference)));
    }

    [Test]
    public void EachGap_StopsTheProjection()
    {
        var assumptions = Assumptions(4.5m);

        Missing(Inputs(1m), null, [], assumptions).ShouldBe([ProjectionGap.Goal]);
        Missing(Inputs(1m), Goal(null), [], assumptions).ShouldBe([ProjectionGap.TargetDate]);
        Missing(Inputs(1m), Goal("2027-06-28"), [], assumptions).ShouldBe([ProjectionGap.TargetDate]);
        Missing(Inputs(1m), Goal("2127-06-29"), [], assumptions).ShouldBe([ProjectionGap.TargetDate]);
        Missing(Inputs(1m), Goal(), [new(false, 0m, true), new(true, 5m, true)], assumptions).ShouldBe([ProjectionGap.Account]);
        Missing(Inputs(1m, profile: "Balanced"), Goal(), [], assumptions).ShouldBe([ProjectionGap.Return]);
        Missing(Inputs(1m), Goal(), [new(true, -1.01m, true)], assumptions).ShouldBe([ProjectionGap.StartingAmount]);
        Missing(Inputs(1m), Goal(), [new(true, -1m, true)], assumptions).ShouldBeEmpty();
    }

    [Test]
    public void TheGaps_AreListedInTheirOrder()
    {
        Missing(Inputs(profile: "Balanced"), Goal(null), [new(false, -1m, true)], Assumptions(4.5m)).ShouldBe(
            [ProjectionGap.TargetDate, ProjectionGap.Account, ProjectionGap.Return, ProjectionGap.StartingAmount]);
        Missing(Inputs(profile: "Balanced"), null, [new(false, -1m, true)], Assumptions(4.5m)).ShouldBe(
            [ProjectionGap.Goal, ProjectionGap.Account, ProjectionGap.Return, ProjectionGap.StartingAmount]);
    }

    /// <summary>R24: the largest inputs that a write takes stay inside the decimal type.</summary>
    [Test]
    public void TheLargestInputs_AreWorkedOut()
    {
        var inputs = Inputs(999_999_999_999.9999m, 999_999_999_999.9999m, 60);

        foreach (var (returned, growth) in new[] { (20m, 20m), (20m, 19.99m), (20m, 0m), (0m, 20m) })
        {
            WorkOut(inputs, Assumptions(returned, inflation: 0m, growth, whileSpent: 20m), 100).Projected.ShouldBeGreaterThan(0m);
        }
    }

    private static GoalProjectionResult WorkOut(GoalProjectionInputs inputs, ProjectionAssumptionsVersion assumptions, int years)
    {
        var outcome = GoalProjection.WorkOut(
            inputs, new ProjectedGoal(null, null, AsOf.AddYears(years)), [], assumptions, AsOf);
        outcome.Missing.ShouldBeEmpty();
        return outcome.Result.ShouldNotBeNull();
    }

    private static IReadOnlyList<ProjectionGap> Missing(
        GoalProjectionInputs inputs, ProjectedGoal? goal, ProjectedAccount[] accounts, ProjectionAssumptionsVersion assumptions)
    {
        var outcome = GoalProjection.WorkOut(inputs, goal, accounts, assumptions, AsOf);
        (outcome.Result is null).ShouldBe(outcome.Missing.Count > 0);
        return outcome.Missing;
    }

    private static ProjectedGoal Goal(string? targetDate = "2051-06-30") =>
        new(null, null, targetDate is null ? null : Day(targetDate));

    private static GoalProjectionInputs Inputs(
        decimal? other = null, decimal? added = null, int? spending = null, string profile = "Growth") =>
        new(Guid.NewGuid(), "NZD", [], other, added, profile, spending);

    /// <summary>A version whose one return is for the profile Growth.</summary>
    private static ProjectionAssumptionsVersion Assumptions(
        decimal returned, decimal inflation = 2m, decimal growth = 3.5m, decimal whileSpent = 2.5m) =>
        ProjectionAssumptionsVersion.Write(
            1, 2, new ProjectionAssumptionsContent(null, inflation, growth, whileSpent, [new("Growth", returned)]), ["Growth"]);

    private static DateOnly Day(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static decimal? Number(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);
}
