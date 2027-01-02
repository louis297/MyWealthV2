using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R14 to R18, R20 to R24 and R29 (docs/features/fund-tax.md): a quarter from its lines, its release, its outcome
/// and its payment, with the figures of §1.1.</summary>
public class FundTaxQuarterTests
{
    private const int Admin = 41;

    private static FundTaxLine LineOf(FundTaxQuarter quarter, int account) =>
        quarter.Lines.Where(line => line.AccountId == account).ShouldHaveSingleItem();

    [Test]
    public void AQuarter_IsWorkedOutFromItsLines()
    {
        var quarter = WorkedOut();

        quarter.PublicId.ShouldNotBe(Guid.Empty);
        (quarter.TenantId, quarter.ManagedFundId).ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId));
        (quarter.TaxYear, quarter.Quarter, quarter.From, quarter.To).ShouldBe((2028, 3, Wednesday, Friday));
        (quarter.Status, quarter.Complete, quarter.PaymentStatus).ShouldBe((FundTaxQuarterStatus.Ready, true, FundTaxPaymentStatus.None));
        (quarter.AttributedAmount, quarter.TaxPayable, quarter.AppliedDay).ShouldBe((4_500m, null, null));
        (quarter.WorkedOutRunId, quarter.WorkedOutAt).ShouldBe((RunId, At));
        quarter.Allowed.ShouldBeEmpty();

        var c = LineOf(quarter, C);
        c.PublicId.ShouldNotBe(Guid.Empty);
        (c.TenantId, c.CustomerUserId, c.RatePercent, c.RateBasis).ShouldBe((DealingFixtures.TenantId, 3, 10.5m, InvestorRateBasis.Notified));
        (c.AttributedAmount, c.Tax, c.NetTax).ShouldBe((549m, 57.65m, -42m));
        (c.ImputationCredits, c.ImputationCreditsUsed).ShouldBe((42m, 42m));
        (c.ForeignTaxCredits, c.ForeignTaxCreditsBroughtForward, c.ForeignTaxCreditsUsed).ShouldBe((60m, 0m, 57.65m));
        (c.ForeignTaxCreditsCarriedForward, c.ForeignTaxCreditsForfeited).ShouldBe((2.35m, 0m));
        (c.Outcome, c.Units, c.Amount, c.AppliedAt).ShouldBe((null, null, null, null));
        quarter.Lines.Select(line => line.NetTax).ShouldBe([172.40m, -9.87m, -42m, 0m, 165.20m]);
    }

    [Test]
    public void TheCreditsOfALine_AreRoundedOnce()
    {
        var quarter = WorkedOut(inputs: [new(A, 1, Rate(28m), 100.00000001m, 0.00666666m, 1.23456789m, 0m)]);

        var line = quarter.Lines.ShouldHaveSingleItem();
        (line.AttributedAmount, line.Tax).ShouldBe((100.00000001m, 28m));
        (line.ImputationCredits, line.ForeignTaxCredits, line.NetTax).ShouldBe((0.01m, 1.23m, 26.76m));
    }

    [Test]
    public void AQuarterWithNoLine_IsStoredToo()
    {
        var quarter = WorkedOut(inputs: []);
        quarter.Lines.ShouldBeEmpty();
        quarter.AttributedAmount.ShouldBe(0m);

        quarter.MarkApplied(Monday, Price, RunId, At);

        (quarter.Status, quarter.TaxPayable, quarter.PaymentStatus).ShouldBe((FundTaxQuarterStatus.Applied, 0m, FundTaxPaymentStatus.None));
    }

    [Test]
    public void AnAccount_HasOneLine() =>
        Should.Throw<DomainException>(() => WorkedOut(inputs: [Inputs()[0], Inputs()[0]]));

    /// <summary>R14: only once its last day is attributed.</summary>
    [Test]
    public void AQuarterWhoseLastDayIsNotAttributed_IsRefused()
    {
        foreach (var through in new DateOnly?[] { null, Friday.AddDays(-1) })
        {
            Should.Throw<DomainException>(() => FundTaxQuarter.WorkOut(Attributed(through), Quarter, true, Inputs(), RunId, At));
        }

        FundTaxQuarter.WorkOut(Attributed(Friday.AddDays(3)), Quarter, true, Inputs(), RunId, At).To.ShouldBe(Friday);
    }

    [Test]
    public void AFundWithNoUnit_HasNoQuarter() =>
        Should.Throw<DomainException>(() =>
            FundTaxQuarter.WorkOut(DealingFixtures.Fund(withUnit: false), Quarter, true, [], RunId, At));

    [Test]
    public void AnIncompleteQuarter_IsHeld_UntilAPersonReleasesIt()
    {
        var quarter = WorkedOut(complete: false);
        (quarter.Status, quarter.Complete).ShouldBe((FundTaxQuarterStatus.Held, false));
        quarter.Allowed.ShouldBe([FundTaxQuarterStep.Release]);
        Should.Throw<DomainException>(() => Apply(LineOf(quarter, A), 400_000m));

        quarter.Release("  The tax adviser has the income of the holding.  ", Admin, At.AddHours(1));

        (quarter.Status, quarter.Complete).ShouldBe((FundTaxQuarterStatus.Ready, false));
        (quarter.ReleaseReason, quarter.ReleasedByUserId, quarter.ReleasedAt)
            .ShouldBe(("The tax adviser has the income of the holding.", Admin, At.AddHours(1)));
        LineOf(quarter, A).NetTax.ShouldBe(172.40m);
        Should.Throw<FundTaxQuarterStatusException>(() => quarter.Release("Again.", Admin, At)).Message.ShouldBe("This quarter is not held.");
    }

    [Test]
    public void ARelease_NeedsAReason()
    {
        var quarter = WorkedOut(complete: false);

        Should.Throw<DomainException>(() => quarter.Release("  ", Admin, At));
        Should.Throw<DomainException>(() => quarter.Release(new string('x', 501), Admin, At));

        quarter.Status.ShouldBe(FundTaxQuarterStatus.Held);
        quarter.Release(new string('x', 500), Admin, At);
    }

    [Test]
    public void TheOutcomes_AreStoredOnTheLines()
    {
        var quarter = WithOutcomes();

        var a = LineOf(quarter, A);
        (a.Outcome, a.AppliedRatePercent, a.Price, a.HeldBefore).ShouldBe((FundTaxLineOutcome.UnitsCancelled, 28m, Price, 400_000m));
        (a.Units, a.Amount, a.TransactionId, a.AppliedAt).ShouldBe((165.4511m, 172.40m, 900 + A, At));
        var e = LineOf(quarter, E);
        (e.Outcome, e.AppliedRatePercent, e.HeldBefore, e.Units, e.Amount, e.TransactionId)
            .ShouldBe((FundTaxLineOutcome.Exited, 0m, 0m, 0m, 0m, null));
        (e.RatePercent, e.Tax, e.NetTax).ShouldBe((28m, 235.20m, 165.20m));
        quarter.Lines.Select(line => line.Outcome).ShouldBe(
        [
            FundTaxLineOutcome.UnitsCancelled, FundTaxLineOutcome.UnitsIssued, FundTaxLineOutcome.UnitsIssued,
            FundTaxLineOutcome.ZeroRated, FundTaxLineOutcome.Exited
        ]);
    }

    [Test]
    public void ALine_IsAppliedOnce_WithATransactionWhenUnitsMove()
    {
        var quarter = WorkedOut();
        var a = LineOf(quarter, A);
        Should.Throw<DomainException>(() => a.Apply(400_000m, Price, 4, 2, transactionId: null, At));
        Should.Throw<DomainException>(() => LineOf(quarter, D).Apply(80_000m, Price, 4, 2, transactionId: 9, At));
        a.Outcome.ShouldBeNull();
        a.Apply(400_000m, Price, 4, 2, 9, At);

        Should.Throw<DomainException>(() => a.Apply(400_000m, Price, 4, 2, 10, At));

        a.TransactionId.ShouldBe(9);
    }

    [Test]
    public void AnAppliedQuarter_HasItsTotals()
    {
        var quarter = Applied();

        (quarter.Status, quarter.AppliedDay, quarter.Price).ShouldBe((FundTaxQuarterStatus.Applied, Monday, Price));
        (quarter.AppliedRunId, quarter.AppliedAt).ShouldBe((RunId + 1, At.AddDays(3)));
        (quarter.UnitsCancelled, quarter.UnitsIssued, quarter.TaxPayable).ShouldBe((165.4511m, 49.7792m, 120.53m));
        quarter.PaymentStatus.ShouldBe(FundTaxPaymentStatus.Due);
        quarter.Allowed.ShouldBe([FundTaxQuarterStep.RecordPayment, FundTaxQuarterStep.MakeExitNotices]);
        Should.Throw<DomainException>(() => quarter.MarkApplied(Monday, Price, RunId, At));
    }

    /// <summary>Fund-tax-statements R23, R26: the event that has the exit notices made, once, and what they can be asked for of.</summary>
    [Test]
    public void AQuarterThatIsApplied_RaisesItsEvent()
    {
        var quarter = WithOutcomes();
        quarter.DomainEvents.ShouldBeEmpty();
        Should.Throw<FundTaxQuarterStatusException>(quarter.EnsureApplied).Message.ShouldBe("This quarter is not applied.");

        quarter.MarkApplied(Monday, Price, RunId + 1, At.AddDays(3));

        var applied = quarter.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<FundTaxQuarterApplied>();
        (applied.TenantId, applied.FundTaxQuarterId, applied.OccurredAt).ShouldBe((quarter.TenantId, quarter.PublicId, At.AddDays(3)));
        Should.NotThrow(quarter.EnsureApplied);
    }

    [Test]
    public void AResidual_IsCancelled_AndItsValueIsOwed()
    {
        var quarter = WorkedOut(inputs: [Inputs()[4]]);
        var line = LineOf(quarter, E);
        Apply(line, 100m);

        quarter.MarkApplied(Monday, Price, RunId, At);

        line.Outcome.ShouldBe(FundTaxLineOutcome.Exited);
        (quarter.UnitsCancelled, quarter.TaxPayable).ShouldBe((100m, 104.20m));
    }

    [Test]
    public void AQuarterWithALineThatHasNoOutcome_IsNotApplied()
    {
        var quarter = WorkedOut();
        Apply(LineOf(quarter, A), 400_000m);

        Should.Throw<DomainException>(() => quarter.MarkApplied(Monday, Price, RunId, At));
        Should.Throw<DomainException>(() => WorkedOut(complete: false, inputs: []).MarkApplied(Monday, Price, RunId, At));
    }

    [Test]
    public void ForeignTax_GoesToTheNextQuarter_ButNotFromAnExitedLine()
    {
        var quarter = WorkedOut();
        LineOf(quarter, C).CarriedToNextQuarter.ShouldBe(2.35m);
        LineOf(quarter, A).CarriedToNextQuarter.ShouldBe(0m);

        Apply(LineOf(quarter, C), 0m);

        LineOf(quarter, C).Outcome.ShouldBe(FundTaxLineOutcome.Exited);
        (LineOf(quarter, C).ForeignTaxCreditsCarriedForward, LineOf(quarter, C).CarriedToNextQuarter).ShouldBe((2.35m, 0m));
    }

    [Test]
    public void ThePayment_IsRecorded_WhenNothingIsOutstanding()
    {
        Should.Throw<FundTaxQuarterStatusException>(() => WorkedOut().EnsurePaymentDue());
        var quarter = Applied();
        quarter.EnsurePaymentDue();

        foreach (var amount in new[] { 0m, -1m, 120.54m })
        {
            Should.Throw<DomainException>(() => quarter.Settle(amount, At));
        }

        quarter.Settle(120.53m, At.AddDays(18));

        (quarter.PaymentStatus, quarter.PaidAmount, quarter.Outstanding, quarter.PaymentRecordedAt)
            .ShouldBe((FundTaxPaymentStatus.Recorded, 120.53m, 0m, At.AddDays(18)));
        quarter.Allowed.ShouldBe([FundTaxQuarterStep.MakeExitNotices]);
        Should.Throw<FundTaxQuarterStatusException>(() => quarter.Settle(1m, At))
            .Message.ShouldBe("This quarter has no payment to record.");
    }

    [Test]
    public void TheDaysTheActNames_AreWorkedOut()
    {
        FundTaxRules.PaymentDueOn(Friday).ShouldBe(new DateOnly(2028, 1, 31));
        FundTaxRules.AdjustmentDueOn(Friday).ShouldBe(new DateOnly(2028, 2, 29));
        FundTaxRules.PaymentDueOn(new DateOnly(2028, 3, 31)).ShouldBe(new DateOnly(2028, 4, 30));
        FundTaxRules.AdjustmentDueOn(new DateOnly(2028, 3, 31)).ShouldBe(new DateOnly(2028, 5, 31));
    }
}
