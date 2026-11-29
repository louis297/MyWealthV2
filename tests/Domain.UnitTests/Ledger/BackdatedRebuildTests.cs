using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Ledger;

/// <summary>Backdated-entries §1.1 and §7: the plan of the ledger replay an entry or a reverse ends with. The entry plans
/// as if the row agreed (R18, R20), so the projection given is the sum of the legs.</summary>
public class BackdatedRebuildTests
{
    [Test]
    public void Example1_RestatesT3AndT4()
    {
        var plan = Plan(BackdatedExample1);

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(3, -400m, -520m), (4, -300m, -390m)]);
        plan.Before.ShouldBe(new HoldingFigure(130m, 1900m));
        plan.After.ShouldBe(new HoldingFigure(130m, 1690m));
    }

    [Test]
    public void Example2_RestatesU4_AndNotU5()
    {
        var plan = Plan(BackdatedExample2);

        Restatements(plan).ShouldBe([(4, -1500m, -1666.6667m)]);
        plan.Before.ShouldBe(new HoldingFigure(50m, 1000m));
        plan.After.ShouldBe(new HoldingFigure(50m, 833.3333m));
    }

    [Test]
    public void Example4_TheStockInBefore_RemovesTheFault_AndRestatesC2()
    {
        var plan = Plan(BackdatedExample4);

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(2, -200m, -300m)]);
        plan.Before.ShouldBe(new HoldingFigure(50m, 600m));
        plan.After.ShouldBe(new HoldingFigure(50m, 500m));
    }

    [Test]
    public void Example5_RestatesW3_AndAStockInOfTheSameInstantRestatesItAgain()
    {
        var plan = Plan(BackdatedExample5);

        Restatements(plan).ShouldBe([(3, -380m, -228m)]);
        plan.After.ShouldBe(new HoldingFigure(220m, 1672m));

        var again = Restated(BackdatedExample5, plan.Restatements)
            .Append(Leg(5, At(6, 10), MyWealthV2.Domain.Enums.TransactionType.StockIn, 10m, 100m))
            .ToList();
        var second = Plan(again);

        Restatements(second).ShouldBe([(3, -228m, -230.7692m)]);
        second.After.ShouldBe(new HoldingFigure(230m, 1769.2308m));
    }

    [Test]
    public void Example6_TheReverseOfT5_PutsT3AndT4Back()
    {
        var plan = HoldingRebuild.Plan(BackdatedExample6, new HoldingFigure(130m, 1690m));

        Restatements(plan).ShouldBe([(3, -520m, -400m), (4, -390m, -300m)]);
        plan.Before.ShouldBe(new HoldingFigure(30m, 90m));
        plan.After.ShouldBe(new HoldingFigure(30m, 300m));
        plan.ProjectionBefore.ShouldBe(new HoldingFigure(130m, 1690m));
    }

    [Test]
    public void Section7_LegsThatSumBelow0_AreRebuiltTo10At10()
    {
        var plan = Plan(BackdatedSection7);

        plan.Outcome.ShouldBe(HoldingRebuildOutcome.Rebuilt);
        Restatements(plan).ShouldBe([(3, -528.5714m, -100m)]);
        plan.Before.ShouldBe(new HoldingFigure(10m, -418.5714m));
        plan.After.ShouldBe(new HoldingFigure(10m, 10m));
    }

    [TestCaseSource(nameof(Examples))]
    public void APlanMadeAgainAfterItsRestatements_IsUnchanged(IReadOnlyList<HoldingLeg> legs)
    {
        var plan = Plan(legs);

        var again = Restated(legs, plan.Restatements);

        HoldingRebuild.Plan(again, plan.After).Outcome.ShouldBe(HoldingRebuildOutcome.Unchanged);
    }

    private static IEnumerable<TestCaseData> Examples()
    {
        yield return new TestCaseData(BackdatedExample1).SetName("Example1");
        yield return new TestCaseData(BackdatedExample2).SetName("Example2");
        yield return new TestCaseData(BackdatedExample4).SetName("Example4");
        yield return new TestCaseData(BackdatedExample5).SetName("Example5");
        yield return new TestCaseData(BackdatedExample6).SetName("Example6");
        yield return new TestCaseData(BackdatedSection7).SetName("Section7");
    }

    private static HoldingRebuildPlan Plan(IReadOnlyList<HoldingLeg> legs) =>
        HoldingRebuild.Plan(legs, new HoldingFigure(legs.Sum(leg => leg.Quantity), legs.Sum(leg => leg.Cost)));

    private static List<(int, decimal, decimal)> Restatements(HoldingRebuildPlan plan) =>
        plan.Restatements.Select(row => (row.Leg.TransactionId, row.CostBefore, row.CostAfter)).ToList();
}
