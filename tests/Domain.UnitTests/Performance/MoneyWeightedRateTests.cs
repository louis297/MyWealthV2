using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Performance.PerformanceExample;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Account-performance R19, R20: the money-weighted rate, solved by halving between fixed bounds.</summary>
public class MoneyWeightedRateTests
{
    private static decimal Percent(double g, int days) =>
        decimal.Round((decimal)((Math.Pow(g, days) - 1d) * 100d), 4, MidpointRounding.AwayFromZero);

    private static double Solved(decimal openingValue, IReadOnlyList<(int Day, decimal Amount)> flows, decimal closingValue, int dayCount)
    {
        var g = MoneyWeightedRate.Solve(openingValue, flows, closingValue, dayCount);
        g.ShouldNotBeNull();
        return g.Value;
    }

    [Test]
    public void WithNoFlow_TheReturnIsTheChangeOfTheValue()
    {
        var g = MoneyWeightedRate.Solve(1_000.00m, [], 1_100.00m, 10);

        g.ShouldNotBeNull();
        Percent(g.Value, 10).ShouldBe(10.0000m);
    }

    [Test]
    public void TheEquationOfTheWorkedExample_HoldsAtTheAnswer()
    {
        // Day 1 is Friday 3 April; T = 33.
        (int, decimal)[] flows =
        [
            (1, 100_000.00m), (6, 5_000.00m), (7, -5_000.00m), (8, 25_500.00m), (18, -10_000.00m), (21, -132.00m)
        ];

        var g = Solved(0m, flows, 120_369.80m, 33);

        var left = 100_000.00 * Math.Pow(g, 33) + 5_000.00 * Math.Pow(g, 28) - 5_000.00 * Math.Pow(g, 26)
                   + 25_500.00 * Math.Pow(g, 26) - 10_000.00 * Math.Pow(g, 15) - 132.00 * Math.Pow(g, 12);
        left.ShouldBe(120_369.80, 0.0001);
        Math.Round(g, 8).ShouldBe(1.00128259);
        Percent(g, 33).ShouldBe(4.3206m);
    }

    [Test]
    public void ADepositBeforeAGoodMonth_RaisesIt_AndBeforeABadOne_LowersIt()
    {
        // Both have a time-weighted return of 10 %: flat for 30 days and 10 % up for 30, or the other way round.
        var beforeGood = Solved(1_000.00m, [(31, 10_000.00m)], 12_100.00m, 60);
        var beforeBad = Solved(1_000.00m, [(31, 10_000.00m)], 11_100.00m, 60);

        Percent(beforeGood, 60).ShouldBeGreaterThan(10m);
        Percent(beforeBad, 60).ShouldBeLessThan(10m);
    }

    [Test]
    public void ALossOf50Percent() =>
        Percent(Solved(1_000.00m, [], 500.00m, 30), 30).ShouldBe(-50.0000m);

    [Test]
    public void APeriodOfOneDay()
    {
        Percent(Solved(1_000.00m, [], 1_010.00m, 1), 1).ShouldBe(1.0000m);
        Percent(Solved(0m, [(1, 1_000.00m)], 1_010.00m, 1), 1).ShouldBe(1.0000m);
    }

    [Test]
    public void MoneyOut_CountsFromTheEndOfItsDay()
    {
        // 1,000 for one day, of which 500 left at its end: 1,000 × g = 505 + 500.
        Percent(Solved(1_000.00m, [(1, -500.00m)], 505.00m, 1), 1).ShouldBe(0.5000m);
    }

    [Test]
    public void WithNoSignChange_ThereIsNoRate() =>
        MoneyWeightedRate.Solve(1_000.00m, [], 0.00m, 30).ShouldBeNull();

    [Test]
    public void TheSameInputTwice_GivesTheSameDigits()
    {
        (int, decimal)[] flows = [(1, 100_000.00m), (18, -10_000.00m)];

        MoneyWeightedRate.Solve(0m, flows, 92_000.00m, 33).ShouldBe(MoneyWeightedRate.Solve(0m, flows, 92_000.00m, 33));
    }

    [Test]
    public void WorkedExample_TheMoneyWeightedReturns()
    {
        var result = Compute(Apr(3), May(5));

        (result.MoneyWeightedNet.Status, result.MoneyWeightedNet.ReturnPercent, result.MoneyWeightedNet.AnnualisedPercent)
            .ShouldBe((Domain.Performance.ReturnStatus.Ok, 4.3206m, null));
        (result.MoneyWeightedGross.Status, result.MoneyWeightedGross.ReturnPercent).ShouldBe((Domain.Performance.ReturnStatus.Ok, 4.3780m));
    }

    [TestCase(6, 30, 3.5595, 3.5595)]
    [TestCase(31, 35, 0.6773, 0.7329)]
    public void WorkedExample_TheOtherPeriods(int fromDay, int toDay, decimal net, decimal gross)
    {
        var result = Compute(Apr(1).AddDays(fromDay - 1), Apr(1).AddDays(toDay - 1));

        (result.MoneyWeightedNet.ReturnPercent, result.MoneyWeightedGross.ReturnPercent).ShouldBe((net, gross));
    }

    [Test]
    public void WithNoExternalFlow_TheTwoReturnsAreEqual()
    {
        var result = Compute(May(3), May(5));

        result.MoneyWeightedNet.ReturnPercent.ShouldBe(result.TimeWeighted.Net.ReturnPercent);
        result.MoneyWeightedGross.ReturnPercent.ShouldBe(result.TimeWeighted.Gross.ReturnPercent);
    }
}
