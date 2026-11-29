using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Ledger;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Ledger.LedgerExamples;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Ledger-replay R20, R21, R25: the record of a <c>Rebuilt</c> plan.</summary>
public class LedgerReplayTests
{
    private const int TenantId = 1;
    private const int AccountId = 2;
    private const int InstrumentId = 11;
    private const int Person = 40;
    private static readonly DateTimeOffset ReplayedAt = new(2026, 11, 30, 2, 10, 0, TimeSpan.Zero);

    [Test]
    public void Example2_TheRecord_HoldsTheFiguresAndTheTwoLegs()
    {
        var plan = HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m));

        var record = Record(plan);

        record.PublicId.ShouldNotBe(Guid.Empty);
        record.TenantId.ShouldBe(TenantId);
        record.AccountId.ShouldBe(AccountId);
        record.InstrumentId.ShouldBe(InstrumentId);
        record.Cause.ShouldBe(LedgerReplayCause.Repair);
        record.RanByUserId.ShouldBe(Person);
        record.ReplayedAt.ShouldBe(ReplayedAt);
        record.Quantity.ShouldBe(230m);
        record.CostCurrency.ShouldBe("USD");
        record.CostBefore.ShouldBe(1581.25m);
        record.CostAfter.ShouldBe(1495m);
        record.ProjectionQuantityBefore.ShouldBe(230m);
        record.ProjectionCostBefore.ShouldBe(1581.25m);
        record.RestatedLegs.ShouldBe(2);
        record.Legs.Select(leg => (leg.TenantId, leg.TransactionId, leg.CostBefore, leg.CostAfter))
            .ShouldBe([(TenantId, 2, -400m, -520m), (TenantId, 7, -618.75m, -585m)]);
        record.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void Example4_NoRowBefore_LeavesBothProjectionFiguresNull()
    {
        var plan = HoldingRebuild.Plan(Example4, null);

        var record = Record(plan);

        record.Quantity.ShouldBe(0m);
        record.CostBefore.ShouldBe(-450m);
        record.CostAfter.ShouldBe(0m);
        record.ProjectionQuantityBefore.ShouldBeNull();
        record.ProjectionCostBefore.ShouldBeNull();
        record.RestatedLegs.ShouldBe(1);
        record.Legs.ShouldHaveSingleItem().CostAfter.ShouldBe(-100m);
    }

    [Test]
    public void TheRowAlone_GivesARecordWithNoLeg()
    {
        var legs = new[]
        {
            Leg(1, At(1, 1), TransactionType.Buy, 100m, 1000m),
            Leg(2, At(1, 2), TransactionType.Sell, -40m, -400m)
        };
        var plan = HoldingRebuild.Plan(legs, new HoldingFigure(60m, 700m));

        var record = Record(plan);

        record.Legs.ShouldBeEmpty();
        record.RestatedLegs.ShouldBe(0);
        record.CostBefore.ShouldBe(600m);
        record.CostAfter.ShouldBe(600m);
        record.ProjectionQuantityBefore.ShouldBe(60m);
        record.ProjectionCostBefore.ShouldBe(700m);
    }

    [TestCaseSource(nameof(NotRebuilt))]
    public void APlanThatIsNotRebuilt_IsRefused(HoldingRebuildPlan plan)
    {
        Should.Throw<DomainException>(() => Record(plan));
    }

    [Test]
    public void ARepair_WithNoPerson_IsRefused()
    {
        var plan = HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m));

        Should.Throw<DomainException>(() => LedgerReplay.Record(
            plan, TenantId, AccountId, InstrumentId, LedgerReplayCause.Repair, null, ReplayedAt, "USD"));
    }

    [TestCase(LedgerReplayCause.Entry)]
    [TestCase(LedgerReplayCause.Reversal)]
    public void AnEntryOrAReversal_KeepsTheTransactionThatCausedIt(LedgerReplayCause cause)
    {
        var plan = HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m));

        var record = LedgerReplay.Record(
            plan, TenantId, AccountId, InstrumentId, cause, Person, ReplayedAt, "USD", causeTransactionId: 9);

        record.Cause.ShouldBe(cause);
        record.CauseTransactionId.ShouldBe(9);
        record.RanByUserId.ShouldBe(Person);
    }

    [Test]
    public void ARepair_NamesNoTransaction()
    {
        Record(HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m))).CauseTransactionId.ShouldBeNull();
    }

    [Test]
    public void AReversal_WithNoPerson_IsKept()
    {
        var plan = HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m));

        var record = LedgerReplay.Record(
            plan, TenantId, AccountId, InstrumentId, LedgerReplayCause.Reversal, null, ReplayedAt, "USD", causeTransactionId: 9);

        record.RanByUserId.ShouldBeNull();
    }

    /// <summary>Outside-date booking R23: a flow's Transaction booked on its outside date causes an <c>Entry</c> with no
    /// person.</summary>
    [Test]
    public void AnEntry_WithNoPerson_IsKept()
    {
        var plan = HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m));

        var record = Should.NotThrow(() => LedgerReplay.Record(
            plan, TenantId, AccountId, InstrumentId, LedgerReplayCause.Entry, null, ReplayedAt, "USD", causeTransactionId: 9));

        record.RanByUserId.ShouldBeNull();
        record.Cause.ShouldBe(LedgerReplayCause.Entry);
    }

    [TestCase(LedgerReplayCause.Entry, Person, null)]
    [TestCase(LedgerReplayCause.Reversal, Person, null)]
    [TestCase(LedgerReplayCause.Repair, Person, 9)]
    [TestCase((LedgerReplayCause)3, Person, 9)]
    public void ACauseWithoutWhatItNeeds_IsRefused(LedgerReplayCause cause, int? person, int? causeTransactionId)
    {
        var plan = HoldingRebuild.Plan(Example2, new HoldingFigure(230m, 1581.25m));

        Should.Throw<DomainException>(() => LedgerReplay.Record(
            plan, TenantId, AccountId, InstrumentId, cause, person, ReplayedAt, "USD", causeTransactionId));
    }

    [Test]
    public void TheRecord_HasNoPublicMutator()
    {
        typeof(LedgerReplay).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName)
            .ShouldBeEmpty();
        typeof(LedgerReplay).GetProperties()
            .Where(property => property.DeclaringType == typeof(LedgerReplay) && property.SetMethod is { IsPublic: true })
            .ShouldBeEmpty();
        typeof(LedgerReplayLeg).GetProperties().Where(property => property.SetMethod is { IsPublic: true }).ShouldBeEmpty();
    }

    private static IEnumerable<TestCaseData> NotRebuilt()
    {
        yield return new TestCaseData(HoldingRebuild.Plan(Example3, new HoldingFigure(30m, 300m))).SetName("Fault");
        yield return new TestCaseData(HoldingRebuild.Plan(
            [Leg(1, At(1, 1), TransactionType.Buy, 100m, 1000m)], new HoldingFigure(100m, 1000m))).SetName("Unchanged");
        yield return new TestCaseData(HoldingRebuild.Plan(
            [
                Leg(1, At(1, 1), TransactionType.StockIn, 100m, 1000m, reversed: true),
                Leg(2, At(1, 2), TransactionType.StockIn, 100m, 500m),
                Leg(3, At(1, 3), TransactionType.Reversal, -100m, -900m)
            ],
            new HoldingFigure(100m, 600m))).SetName("Unbalanced");
    }

    private static LedgerReplay Record(HoldingRebuildPlan plan) =>
        LedgerReplay.Record(plan, TenantId, AccountId, InstrumentId, LedgerReplayCause.Repair, Person, ReplayedAt, "USD");
}
