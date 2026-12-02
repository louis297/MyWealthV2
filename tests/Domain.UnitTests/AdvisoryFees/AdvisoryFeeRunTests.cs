using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R21: a run is stored with its trigger, its person and its counts, and ends once.</summary>
public class AdvisoryFeeRunTests
{
    private static readonly DateOnly Through = new(2027, 1, 20);
    private static readonly DateTimeOffset Started = new(2027, 1, 22, 13, 30, 1, TimeSpan.Zero);

    [Test]
    public void Start_ScheduledWithNoPerson_HasZeroCounts()
    {
        var run = AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.Scheduled, null, Started);

        (run.TenantId, run.ThroughDate, run.Trigger, run.RanByUserId, run.StartedAt, run.CompletedAt)
            .ShouldBe((1, Through, AdvisoryFeeRunTrigger.Scheduled, (int?)null, Started, (DateTimeOffset?)null));
        (run.AccountsProcessed, run.AccountsFailed, run.DaysAccrued, run.DaysIncomplete).ShouldBe((0, 0, 0, 0));
        run.PublicId.ShouldNotBe(Guid.Empty);
    }

    [Test]
    public void Start_ManualWithAPerson_IsKept()
    {
        AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.Manual, 5, Started).RanByUserId.ShouldBe(5);
    }

    [Test]
    public void Start_APersonThatDoesNotFitTheTrigger_IsRefused()
    {
        Should.Throw<DomainException>(() => AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.Scheduled, 5, Started));
        Should.Throw<DomainException>(() => AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.Manual, null, Started));
        Should.Throw<DomainException>(() => AdvisoryFeeRun.Start(1, Through, (AdvisoryFeeRunTrigger)3, 5, Started));
    }

    [Test]
    public void Start_AClosureRun_NamesItsAccountAndPerson()
    {
        var run = AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.AccountClosure, 5, Started, accountId: 42);

        (run.Trigger, run.RanByUserId, run.AccountId).ShouldBe((AdvisoryFeeRunTrigger.AccountClosure, (int?)5, (int?)42));
    }

    [Test]
    public void Start_AClosureRunWithoutAnAccountOrAPerson_IsRefused()
    {
        Should.Throw<DomainException>(() => AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.AccountClosure, 5, Started));
        Should.Throw<DomainException>(() =>
            AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.AccountClosure, null, Started, accountId: 42));
    }

    [TestCase(AdvisoryFeeRunTrigger.Scheduled, null)]
    [TestCase(AdvisoryFeeRunTrigger.Manual, 5)]
    public void Start_AnAccountOnAnotherTrigger_IsRefused(AdvisoryFeeRunTrigger trigger, int? ranBy)
    {
        Should.Throw<DomainException>(() => AdvisoryFeeRun.Start(1, Through, trigger, ranBy, Started, accountId: 42));
    }

    [Test]
    public void Start_ARunOfAnotherTrigger_NamesNoAccount()
    {
        AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.Manual, 5, Started).AccountId.ShouldBeNull();
    }

    [Test]
    public void Complete_Once_WithItsCounts()
    {
        var run = AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.Scheduled, null, Started);

        run.Complete(1, 0, 2, 0, Started.AddSeconds(1));

        (run.AccountsProcessed, run.AccountsFailed, run.DaysAccrued, run.DaysIncomplete, run.CompletedAt)
            .ShouldBe((1, 0, 2, 0, (DateTimeOffset?)Started.AddSeconds(1)));
        Should.Throw<DomainException>(() => run.Complete(1, 0, 2, 0, Started.AddSeconds(2)));
    }

    [TestCase(-1, 0, 0, 0)]
    [TestCase(1, 2, 0, 0)]
    [TestCase(1, 0, -1, 0)]
    [TestCase(1, 0, 2, 3)]
    public void Complete_CountsThatDoNotFit_AreRefused(int processed, int failed, int days, int incomplete)
    {
        var run = AdvisoryFeeRun.Start(1, Through, AdvisoryFeeRunTrigger.Scheduled, null, Started);

        Should.Throw<DomainException>(() => run.Complete(processed, failed, days, incomplete, Started));
    }

    /// <summary>Advisory-fee-collection R23: the run also keeps the charges it wrote and the collections it posted.</summary>
    [Test]
    public void Complete_KeepsTheChargesAndTheCollections()
    {
        var run = AdvisoryFeeRun.Start(1, new DateOnly(2027, 4, 30), AdvisoryFeeRunTrigger.Scheduled, null, Started);

        run.Complete(4, 0, 4, 0, Started.AddSeconds(2), chargesCreated: 3, collectionsPosted: 2);

        (run.ChargesCreated, run.CollectionsPosted).ShouldBe((3, 2));
    }

    [TestCase(-1, 0)]
    [TestCase(0, -1)]
    public void Complete_ANegativeChargeOrCollectionCount_IsRefused(int charges, int collections)
    {
        var run = AdvisoryFeeRun.Start(1, new DateOnly(2027, 4, 30), AdvisoryFeeRunTrigger.Scheduled, null, Started);

        Should.Throw<DomainException>(() => run.Complete(1, 0, 1, 0, Started, charges, collections));
    }
}
