using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Valuations;

/// <summary>Valuation-run R13, fund-valuation R22 and fund-units R37: the stored run and its counts.</summary>
public class ValuationRunTests
{
    private static readonly DateTimeOffset At = new(2026, 3, 6, 13, 0, 1, TimeSpan.Zero);
    private static readonly DateOnly Through = new(2026, 3, 4);

    [Test]
    public void Start_SetsFields_WithZeroCounts_AndNoEnd()
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Manual, 7, At);

        (run.TenantId, run.ThroughDate, run.Trigger, run.RanByUserId, run.StartedAt)
            .ShouldBe((1, Through, ValuationRunTrigger.Manual, (int?)7, At));
        run.PublicId.ShouldNotBe(Guid.Empty);
        run.CompletedAt.ShouldBeNull();
        (run.AccountsProcessed, run.AccountsFailed, run.DaysValued, run.DaysIncomplete).ShouldBe((0, 0, 0, 0));
        FundCounts(run).ShouldBe((0, 0, 0, 0, 0));
        UnitCounts(run).ShouldBe((0, 0, 0));
    }

    [TestCase(ValuationRunTrigger.Scheduled, 7)]
    [TestCase(ValuationRunTrigger.Manual, null)]
    [TestCase((ValuationRunTrigger)2, 7)]
    public void Start_WithAPersonThatDoesNotFitTheTrigger_IsRefused(ValuationRunTrigger trigger, int? ranBy)
    {
        Should.Throw<DomainException>(() => ValuationRun.Start(1, Through, trigger, ranBy, At));
    }

    [Test]
    public void Complete_SetsTheCounts_Once()
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        run.Complete(Counts(4, 1, 2, 0, 3, 1, 1, 5, 2, 3, 2, 1), At.AddSeconds(2));

        (run.AccountsProcessed, run.AccountsFailed, run.DaysValued, run.DaysIncomplete).ShouldBe((4, 1, 2, 0));
        FundCounts(run).ShouldBe((3, 1, 1, 5, 2));
        UnitCounts(run).ShouldBe((3, 2, 1));
        run.CompletedAt.ShouldBe(At.AddSeconds(2));
        Should.Throw<DomainException>(() => run.Complete(Counts(1, 0, 2, 0), At.AddSeconds(3)));
        run.CompletedAt.ShouldBe(At.AddSeconds(2));
    }

    [TestCase(-1, 0, 0, 0)]
    [TestCase(1, -1, 0, 0)]
    [TestCase(1, 2, 0, 0)]
    [TestCase(1, 0, -1, 0)]
    [TestCase(1, 0, 2, 3)]
    [TestCase(1, 0, 2, -1)]
    public void Complete_WithCountsThatDoNotFit_IsRefused(int processed, int failed, int days, int incomplete)
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        Should.Throw<DomainException>(() => run.Complete(Counts(processed, failed, days, incomplete), At));
        run.CompletedAt.ShouldBeNull();
    }

    /// <summary>Fund-valuation R22: a fund that failed or waits had a day to value, and one fund does not do both.</summary>
    [TestCase(-1, 0, 0, 0, 0)]
    [TestCase(1, -1, 0, 0, 0)]
    [TestCase(1, 0, -1, 0, 0)]
    [TestCase(1, 2, 0, 0, 0)]
    [TestCase(1, 0, 2, 0, 0)]
    [TestCase(1, 1, 1, 0, 0)]
    [TestCase(1, 0, 0, -1, 0)]
    [TestCase(1, 0, 0, 2, 3)]
    [TestCase(1, 0, 0, 2, -1)]
    public void Complete_WithFundCountsThatDoNotFit_IsRefused(int processed, int failed, int waiting, int days, int incomplete)
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        Should.Throw<DomainException>(() => run.Complete(Counts(1, 0, 2, 0, processed, failed, waiting, days, incomplete), At));
        run.CompletedAt.ShouldBeNull();
    }

    /// <summary>Fund-units R37: an account that waits had a day to value and did not fail, and a run works out at most one
    /// price for each day of a fund that it stores.</summary>
    [TestCase(-1, 0, 0)]
    [TestCase(2, 0, 0)]
    [TestCase(0, -1, 0)]
    [TestCase(0, 0, -1)]
    [TestCase(0, 2, 1)]
    public void Complete_WithUnitCountsThatDoNotFit_IsRefused(int waiting, int published, int held)
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        Should.Throw<DomainException>(() => run.Complete(Counts(2, 1, 2, 0, 1, 0, 0, 2, 0, waiting, published, held), At));
        run.CompletedAt.ShouldBeNull();
    }

    /// <summary>Fund-dealing R22: a run deals also when it values no day, but only for a fund.</summary>
    [Test]
    public void Complete_KeepsTheInstructionsItDealtAndRejected()
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        run.Complete(Counts(1, 0, 0, 0, funds: 1, dealt: 3, rejected: 2), At);

        (run.InstructionsDealt, run.InstructionsRejected, run.FundDaysValued).ShouldBe((3, 2, 0));
    }

    [TestCase(1, -1, 0)]
    [TestCase(1, 0, -1)]
    [TestCase(0, 1, 0)]
    [TestCase(0, 0, 1)]
    public void Complete_WithInstructionCountsThatDoNotFit_IsRefused(int funds, int dealt, int rejected)
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        Should.Throw<DomainException>(() => run.Complete(Counts(1, 0, 0, 0, funds: funds, dealt: dealt, rejected: rejected), At));
        run.CompletedAt.ShouldBeNull();
    }

    /// <summary>Fund-charges R24: the payment step runs for a fund that had no day to value too.</summary>
    [Test]
    public void Complete_KeepsThePaymentsOfManagementFeesItStored()
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        run.Complete(Counts(1, 0, 0, 0, chargePayments: 2), At);

        (run.FundChargePayments, run.FundsProcessed).ShouldBe((2, 0));
        var other = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);
        Should.Throw<DomainException>(() => other.Complete(Counts(1, 0, 0, 0, funds: 1, chargePayments: -1), At));
        other.CompletedAt.ShouldBeNull();
    }

    /// <summary>Fund-pricing-errors R31: 0 or more, and none when no fund had a day to deal.</summary>
    [Test]
    public void ThePricingErrorsApplied_AreCounted()
    {
        var run = ValuationRun.Start(7, new DateOnly(2027, 6, 21), ValuationRunTrigger.Scheduled, null, At);
        run.PricingErrorsApplied.ShouldBe(0);

        run.Complete(Counts(1, 0, 0, 0, funds: 1, errorsApplied: 2), At);

        run.PricingErrorsApplied.ShouldBe(2);
        var other = ValuationRun.Start(7, new DateOnly(2027, 6, 21), ValuationRunTrigger.Scheduled, null, At);
        Should.Throw<DomainException>(() => other.Complete(Counts(1, 0, 0, 0, funds: 1, errorsApplied: -1), At));
        Should.Throw<DomainException>(() => other.Complete(Counts(1, 0, 0, 0, errorsApplied: 1), At));
    }

    /// <summary>Fund-income R25, R26: the income is worked out for a fund that had no day to value too.</summary>
    [Test]
    public void TheFundIncomes_AreCounted()
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);
        (run.FundIncomeDays, run.FundIncomeDaysIncomplete, run.FundsIncomeWaiting).ShouldBe((0, 0, 0));

        run.Complete(Counts(1, 0, 0, 0) with { FundIncomeDays = 5, FundIncomeDaysIncomplete = 2, FundsIncomeWaiting = 1 }, At);

        (run.FundIncomeDays, run.FundIncomeDaysIncomplete, run.FundsIncomeWaiting, run.FundsProcessed).ShouldBe((5, 2, 1, 0));
    }

    [TestCase(-1, 0, 0)]
    [TestCase(1, -1, 0)]
    [TestCase(1, 2, 0)]
    [TestCase(0, 0, -1)]
    public void Complete_WithIncomeCountsThatDoNotFit_IsRefused(int days, int incomplete, int waiting)
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        Should.Throw<DomainException>(() => run.Complete(
            Counts(1, 0, 0, 0) with { FundIncomeDays = days, FundIncomeDaysIncomplete = incomplete, FundsIncomeWaiting = waiting }, At));
        run.CompletedAt.ShouldBeNull();
    }

    /// <summary>Fund-tax R26, R36: a quarter is worked out in a run that has no day of the fund too.</summary>
    [Test]
    public void TheTaxOfTheFunds_IsCounted()
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);
        (run.FundAttributionDays, run.FundTaxQuartersWorkedOut, run.FundTaxQuartersHeld, run.FundTaxLinesApplied).ShouldBe((0, 0, 0, 0));

        run.Complete(
            Counts(1, 0, 0, 0, funds: 1) with
            {
                FundAttributionDays = 3, FundTaxQuartersWorkedOut = 2, FundTaxQuartersHeld = 1, FundTaxLinesApplied = 5
            },
            At);

        (run.FundAttributionDays, run.FundTaxQuartersWorkedOut, run.FundTaxQuartersHeld, run.FundTaxLinesApplied).ShouldBe((3, 2, 1, 5));
    }

    [TestCase(-1, 0, 0, 0)]
    [TestCase(0, -1, 0, 0)]
    [TestCase(0, 1, -1, 0)]
    [TestCase(0, 1, 2, 0)]
    [TestCase(0, 0, 0, -1)]
    public void Complete_WithTaxCountsThatDoNotFit_IsRefused(int days, int workedOut, int held, int lines)
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        Should.Throw<DomainException>(() => run.Complete(
            Counts(1, 0, 0, 0, funds: 1) with
            {
                FundAttributionDays = days, FundTaxQuartersWorkedOut = workedOut, FundTaxQuartersHeld = held, FundTaxLinesApplied = lines
            },
            At));
        run.CompletedAt.ShouldBeNull();
    }

    /// <summary>Fund-limits R13: a day is checked in a run that has no day of the fund too.</summary>
    [Test]
    public void TheChecksOfTheLimits_AreCounted()
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);
        (run.FundLimitChecks, run.FundLimitBreachesOpened, run.FundLimitBreachesEnded).ShouldBe((0, 0, 0));

        run.Complete(Counts(1, 0, 0, 0) with { FundLimitChecks = 3, FundLimitBreachesOpened = 2, FundLimitBreachesEnded = 1 }, At);

        (run.FundLimitChecks, run.FundLimitBreachesOpened, run.FundLimitBreachesEnded).ShouldBe((3, 2, 1));
    }

    [TestCase(-1, 0, 0)]
    [TestCase(0, -1, 0)]
    [TestCase(0, 0, -1)]
    public void Complete_WithLimitCountsBelowZero_IsRefused(int checks, int opened, int ended)
    {
        var run = ValuationRun.Start(1, Through, ValuationRunTrigger.Scheduled, null, At);

        Should.Throw<DomainException>(() => run.Complete(
            Counts(1, 0, 0, 0) with { FundLimitChecks = checks, FundLimitBreachesOpened = opened, FundLimitBreachesEnded = ended }, At));
        run.CompletedAt.ShouldBeNull();
    }

    private static ValuationRunCounts Counts(
        int accounts, int accountsFailed, int days, int daysIncomplete,
        int funds = 0, int fundsFailed = 0, int fundsWaiting = 0, int fundDays = 0, int fundDaysIncomplete = 0,
        int accountsWaiting = 0, int pricesPublished = 0, int pricesHeld = 0, int dealt = 0, int rejected = 0, int chargePayments = 0,
        int errorsApplied = 0) =>
        new(accounts, accountsFailed, days, daysIncomplete, funds, fundsFailed, fundsWaiting, fundDays, fundDaysIncomplete,
            accountsWaiting, pricesPublished, pricesHeld, dealt, rejected, chargePayments, errorsApplied);

    private static (int, int, int) UnitCounts(ValuationRun run) =>
        (run.AccountsWaiting, run.UnitPricesPublished, run.UnitPricesHeld);

    private static (int, int, int, int, int) FundCounts(ValuationRun run) =>
        (run.FundsProcessed, run.FundsFailed, run.FundsWaiting, run.FundDaysValued, run.FundDaysIncomplete);
}
