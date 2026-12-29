using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundLimitFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-limits R20 to R22 (docs/features/fund-limits.md): the quarter ends of a multi-rate PIE, on §1.1.</summary>
public class PieQuarterEndsTests
{
    private static readonly DateOnly From = new(2027, 12, 29);
    private static readonly DateOnly December = new(2027, 12, 31);
    private static readonly DateOnly March = new(2028, 3, 31);
    private static readonly DateOnly June = new(2028, 6, 30);
    private static readonly DateOnly September = new(2028, 9, 30);
    private static readonly DateOnly NextDecember = new(2028, 12, 31);
    private static readonly DateOnly Today = new(2029, 6, 1);

    /// <summary>Four investors, the largest with half of the units.</summary>
    private static FundInvestorCount Few() => Investors(400_000m, 200_000m, 120_000m, 80_000m);

    /// <summary>22 investors, A with <paramref name="largest"/> of <paramref name="onIssue"/>.</summary>
    private static FundInvestorCount TwentyTwo(decimal largest, decimal onIssue) =>
        Investors([largest, .. Enumerable.Repeat((onIssue - largest) / 21m, 21)]);

    private static readonly FundInvestorCount TooLarge = TwentyTwo(396_000m, 1_850_000m);

    /// <summary>The checks of quarter ends, each with the breaches that it opened or continued.</summary>
    private static List<FundLimitCheck> Checks(params (DateOnly Day, FundInvestorCount Investors)[] days)
    {
        var (open, checks) = (new List<FundLimitBreach>(), new List<FundLimitCheck>());
        foreach (var (day, investors) in days)
        {
            var check = Check(day, investors: investors, taxed: true, target: Target(new TargetMixRowInput(AssetCategory.Other, 100)));
            var changes = FundLimitBreach.Follow(check, open, NetAssetValue, At);
            open.AddRange(changes.Opened);
            open.RemoveAll(changes.Ended.Contains);
            checks.Add(check);
        }

        return checks;
    }

    private static IReadOnlyList<PieQuarterEnd> Of(IReadOnlyList<FundLimitCheck> checks, DateOnly? to = null, params FundLimitBreach[] recorded) =>
        PieQuarterEnds.Of(checks, recorded, From, to, checks[^1].Date);

    private static (DateOnly, bool, PieRequirementState, string)[] States(IReadOnlyList<PieQuarterEnd> ends) =>
        [.. ends.Select(row => (row.QuarterEnd, row.Disregarded, row.State, string.Join(',', row.Requirements.Select(part => part.State))))];

    /// <summary>§1.1: the five quarter ends.</summary>
    [Test]
    public void TheQuarterEndsOfTheExample()
    {
        var ends = Of(Checks((December, Few()), (March, Few()), (June, Few()), (September, TooLarge), (NextDecember, TwentyTwo(350_000m, 1_804_000m))));

        States(ends).ShouldBe(
        [
            (NextDecember, false, PieRequirementState.Met, "Met,Met"), (September, false, PieRequirementState.FirstQuarter, "Met,FirstQuarter"),
            (June, true, PieRequirementState.Disregarded, "Disregarded,Disregarded"), (March, true, PieRequirementState.Disregarded, "Disregarded,Disregarded"),
            (December, true, PieRequirementState.Disregarded, "Disregarded,Disregarded")
        ]);
        ends.Select(row => row.QuarterStart).ShouldBe([new(2028, 10, 1), new(2028, 7, 1), new(2028, 4, 1), new(2028, 1, 1), new(2027, 10, 1)]);
        var largest = ends[1].Requirements[1];
        (largest.Line!.Kind, largest.Line.Measured, largest.RemedyBy).ShouldBe((FundLimitKind.MaximumInvestorInterest, 21.4054m, NextDecember));
        largest.Breach.ShouldBeSameAs(largest.Line.Breach);
        ends.SelectMany(row => row.Requirements).Where(row => row != largest).ShouldAllBe(row => row.RemedyBy == null);
    }

    /// <summary>§1.1: A still holds too much on the next quarter end, and on the one after it.</summary>
    [Test]
    public void AFailureOnTwoQuarterEndsInARow_IsNotRemedied()
    {
        var march = NextDecember.AddMonths(3);
        var ends = Of(Checks((June, Few()), (September, TooLarge), (NextDecember, TooLarge), (march, TooLarge)));

        States(ends).Take(3).ShouldBe(
        [
            (march, false, PieRequirementState.NotRemedied, "Met,NotRemedied"), (NextDecember, false, PieRequirementState.NotRemedied, "Met,NotRemedied"),
            (September, false, PieRequirementState.FirstQuarter, "Met,FirstQuarter")
        ]);
    }

    /// <summary>R22: another requirement, or the same one after a quarter end that it met, starts again.</summary>
    [Test]
    public void AnotherFailure_IsAFirstQuarterAgain()
    {
        var march = NextDecember.AddMonths(3);
        var nineteen = Investors([.. Enumerable.Repeat(100m, 19)]);

        States(Of(Checks((September, TooLarge), (NextDecember, nineteen), (march, TooLarge)))).Take(3).Select(row => row.Item4)
            .ShouldBe(["Met,FirstQuarter", "FirstQuarter,Met", "Met,FirstQuarter"]);
    }

    /// <summary>R22: the read gives what the firm says now, and the next quarter end does not count an excepted failure.</summary>
    [Test]
    public void AnException_IsNoFailure()
    {
        var checks = Checks((September, TooLarge), (NextDecember, TooLarge));
        var breach = checks[0].Lines[1].Breach!;
        breach.Assess(new LimitBreachStatement(LimitBreachOutcome.RequirementNotMet, September, "Cause", "Reason"), 41, "Alex", Today, At);
        States(Of(checks)).Select(row => row.Item3).FirstOrDefault().ShouldBe(PieRequirementState.NotRemedied);

        breach.Assess(new LimitBreachStatement(LimitBreachOutcome.ExceptionApplies, September, "Cause", "Reason"), 41, "Alex", Today, At);

        States(Of(checks)).Take(2).Select(row => (row.Item3, row.Item4)).ShouldBe(
            [(PieRequirementState.Excepted, "Met,Excepted"), (PieRequirementState.Excepted, "Met,Excepted")]);
    }

    /// <summary>R21: from its first day until its last, unless a person withdrew it.</summary>
    [Test]
    public void ARecordedBreach_IsARequirement()
    {
        var fine = Investors([.. Enumerable.Repeat(100m, 25)]);
        var checks = Checks((September, fine), (NextDecember, fine), (NextDecember.AddMonths(3), fine));
        var recorded = Record(FundLimitGroup.PieRequirement);
        recorded.EndByPerson(NextDecember, Today);
        var withdrawn = Record(FundLimitGroup.PieRequirement);
        withdrawn.Withdraw("Wrong", 41, "Alex", At);

        var ends = Of(checks, null, recorded, withdrawn, Record(FundLimitGroup.InvestmentPolicy));

        States(ends).Take(3).Select(row => (row.Item3, row.Item4)).ShouldBe(
        [
            (PieRequirementState.Met, "Met,Met"), (PieRequirementState.NotRemedied, "Met,Met,NotRemedied"), (PieRequirementState.FirstQuarter, "Met,Met,FirstQuarter")
        ]);
        (ends[1].Requirements[2].Line, ends[1].Requirements[2].Breach).ShouldBe((null, recorded));

        static FundLimitBreach Record(FundLimitGroup group) =>
            FundLimitBreach.Record(Fund, group, "Shareholding", "21%", new DateOnly(2028, 9, 1), null, 41, "Alex", Today, At);
    }

    /// <summary>R22: with no unit on issue the second line is not checked, and the first one reads 0.</summary>
    [Test]
    public void ALineThatIsNotChecked_SaysSo()
    {
        var ends = Of(Checks((September, Investors())));

        States(ends).FirstOrDefault().ShouldBe((September, false, PieRequirementState.FirstQuarter, "FirstQuarter,NotChecked"));
    }

    /// <summary>R20: from the quarter of the first day through the last day checked, and none after the last PIE day.</summary>
    [Test]
    public void TheDays_AreThoseOfThePie()
    {
        PieQuarterEnds.DaysOf(From, null, null).ShouldBeEmpty();
        PieQuarterEnds.DaysOf(From, null, December.AddDays(-1)).ShouldBeEmpty();
        PieQuarterEnds.DaysOf(December, null, March).ShouldBe([December, March]);
        PieQuarterEnds.DaysOf(December.AddDays(1), null, June.AddDays(1)).ShouldBe([March, June]);
        PieQuarterEnds.DaysOf(From, March, NextDecember).ShouldBe([December, March]);
        PieQuarterEnds.DaysOf(From, March.AddDays(-1), NextDecember).ShouldBe([December]);
    }

    /// <summary>R21: the first day of the quarter on the day six months and one day after the first day as a PIE, and the day after.</summary>
    [TestCase("2027-12-31", true)]
    [TestCase("2027-12-30", true)]
    [TestCase("2027-12-29", false)]
    [TestCase("2028-01-01", true)]
    public void AQuarter_IsDisregardedForSixMonthsAndADay(string multiRatePieFrom, bool disregarded) =>
        PieRequirements.IsDisregarded(new DateOnly(2028, 7, 1), DateOnly.Parse(multiRatePieFrom)).ShouldBe(disregarded);
}
