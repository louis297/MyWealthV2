using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundChargeFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund charges R23 to R29 (docs/features/fund-charges.md): a payment of a fund charge, started, waiting, paid,
/// refused and returned.</summary>
public class FundChargePaymentTests
{
    private const int FeeTransaction = 71;
    private static readonly FundChargePeriod OfExpense = new(First, new DateOnly(2027, 4, 6), 37, 740m);

    private static FundChargePayment Started()
    {
        var payment = FeeOfMarch();
        payment.StartPayment(FundBank(), FirmBank());
        return payment;
    }

    private static FundChargePayment Paid()
    {
        var payment = Started();
        payment.MarkPaid(PaidAt, FeeTransaction);
        return payment;
    }

    [Test]
    public void TheFeeOfMarch_SaysWhatItCovers_AndWhichRunStoredIt()
    {
        var payment = FeeOfMarch();

        (payment.TenantId, payment.ManagedFundId, payment.Kind, payment.FundExpenseId)
            .ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId, FundChargeKind.ManagementFee, null));
        (payment.PeriodFrom, payment.PeriodTo, payment.Days, payment.AccruedAmount).ShouldBe((First, EndOfMarch, 31, 930.23698630m));
        (payment.AverageBase, payment.Currency, payment.Amount).ShouldBe((1_095_279.0323m, "NZD", 930.24m));
        (payment.ValuationRunId, payment.RequestedByUserId).ShouldBe((ValuationRunId, null));
    }

    [Test]
    public void ThePaymentOfAnExpense_NamesIt_AndThePersonWhoAsked()
    {
        var payment = FundChargePayment.ForExpense(DealingFixtures.Fund(), Expense(), OfExpense, 740.00m, Alex);

        (payment.Kind, payment.FundExpenseId, payment.Amount, payment.AverageBase).ShouldBe((FundChargeKind.Expense, ExpenseId, 740.00m, null));
        (payment.ValuationRunId, payment.RequestedByUserId).ShouldBe((null, Alex));
    }

    /// <summary>R23: <c>FC-</c> and the first 12 characters of the PublicId, which a bank takes as a payment reference.</summary>
    [Test]
    public void TheReference_IsMadeFromThePublicId()
    {
        var payment = FeeOfMarch();

        payment.Reference.ShouldBe("FC-" + payment.PublicId.ToString("N")[..12].ToUpperInvariant());
        Withdrawal.IsValidReference(payment.Reference).ShouldBeTrue();
    }

    [TestCase(0)]
    [TestCase(-0.01)]
    public void AnAmountOf0OrLess_IsNoPayment(decimal amount)
    {
        Should.Throw<DomainException>(() => FundChargePayment.ForManagementFee(DealingFixtures.Fund(), March, amount, ValuationRunId))
            .Message.ShouldBe("A fund charge payment pays more than 0.");
        Should.Throw<DomainException>(() => FundChargePayment.ForExpense(DealingFixtures.Fund(), Expense(), OfExpense, amount, Alex));
    }

    [Test]
    public void AnExpenseOfAnotherFund_IsRefused() =>
        Should.Throw<DomainException>(() => FundChargePayment.ForExpense(
            DealingFixtures.Fund(id: 99), Expense(), OfExpense, 740.00m, Alex));

    [Test]
    public void AStartedPayment_IsBetweenTheTwoBankAccounts()
    {
        var payment = Started();

        (payment.Status, payment.Failure, payment.FundBankAccountId, payment.FirmBankAccountId)
            .ShouldBe((FundChargePaymentStatus.AwaitingPayment, null, FundBankId, FirmBankId));
    }

    [Test]
    public void APaymentTheFundCannotCover_WaitsForCash_AndIsStartedLater()
    {
        var payment = FeeOfMarch();

        payment.WaitForCash(FundBank(), FirmBank());
        (payment.Status, payment.Failure, payment.FundBankAccountId, payment.FirmBankAccountId)
            .ShouldBe((FundChargePaymentStatus.AwaitingCash, null, FundBankId, FirmBankId));

        payment.EnsureCanBePaid();
        payment.StartPayment(FundBank(), FirmBank());
        payment.Status.ShouldBe(FundChargePaymentStatus.AwaitingPayment);
    }

    [Test]
    public void WithNoBankAccount_ItFails_AndIsStartedOnceThereIsOne()
    {
        var payment = FeeOfMarch();

        payment.FailNoBankAccount(FundBank(), null);
        (payment.Status, payment.Failure, payment.FundBankAccountId, payment.FirmBankAccountId)
            .ShouldBe((FundChargePaymentStatus.PaymentFailed, FundChargePaymentFailure.NoBankAccount, FundBankId, null));

        payment.StartPayment(FundBank(), FirmBank());
        (payment.Status, payment.Failure, payment.FirmBankAccountId).ShouldBe((FundChargePaymentStatus.AwaitingPayment, null, FirmBankId));
    }

    [Test]
    public void ABankAccountOfAnotherFund_OfTheCustomers_OfAnotherTenant_OrInAnotherCurrency_IsRefused()
    {
        var usd = Currency.Create("USD", "US Dollar", 2);
        foreach (var fundBank in new[] { FundBank(fundId: 99), FundBank(fundId: null), FundBank(tenantId: 8), FundBank(currency: usd) })
        {
            Should.Throw<DomainException>(() => FeeOfMarch().StartPayment(fundBank, FirmBank()));
        }

        Should.Throw<DomainException>(() => FeeOfMarch().StartPayment(FundBank(), FirmBank(tenantId: 8)));
        Should.Throw<DomainException>(() => FeeOfMarch().StartPayment(FundBank(), FirmBank(currency: usd)));
    }

    [Test]
    public void ThePaidPayment_HasItsTimeAndItsTransaction_AndCannotBePaidAgain()
    {
        var payment = Paid();

        (payment.Status, payment.PaidAt, payment.FeeTransactionId).ShouldBe((FundChargePaymentStatus.Paid, PaidAt, FeeTransaction));
        Should.Throw<FundChargePaymentStatusException>(payment.EnsureCanBePaid).Message.ShouldBe("This payment is Paid and cannot be paid again.");
        Should.Throw<FundChargePaymentStatusException>(() => payment.StartPayment(FundBank(), FirmBank()));
        Should.Throw<FundChargePaymentStatusException>(() => payment.MarkPaid(PaidAt, FeeTransaction));
    }

    [Test]
    public void APaymentWithAnOpenOutgoingPayment_IsNotStartedTwice() =>
        Should.Throw<FundChargePaymentStatusException>(Started().EnsureCanBePaid)
            .Message.ShouldBe("This payment is AwaitingPayment and cannot be paid again.");

    [Test]
    public void ARefusedPayment_Fails_AndIsStartedAgain()
    {
        var payment = Started();

        payment.RejectPayment();
        (payment.Status, payment.Failure).ShouldBe((FundChargePaymentStatus.PaymentFailed, FundChargePaymentFailure.PaymentRejected));

        payment.StartPayment(FundBank(), FirmBank());
        (payment.Status, payment.Failure).ShouldBe((FundChargePaymentStatus.AwaitingPayment, null));
    }

    [Test]
    public void AReturnedPayment_LosesItsTimeAndItsTransaction_AndIsStartedAgain()
    {
        var payment = Paid();

        payment.ReturnPayment();
        (payment.Status, payment.Failure, payment.PaidAt, payment.FeeTransactionId)
            .ShouldBe((FundChargePaymentStatus.PaymentFailed, FundChargePaymentFailure.PaymentReturned, null, null));
        payment.EnsureCanBePaid();
    }

    [Test]
    public void OnlyAnOpenPayment_IsPaidOrRefused_AndOnlyAPaidOne_IsReturned()
    {
        var waiting = FeeOfMarch();
        waiting.WaitForCash(FundBank(), FirmBank());

        Should.Throw<FundChargePaymentStatusException>(() => waiting.MarkPaid(PaidAt, FeeTransaction));
        Should.Throw<FundChargePaymentStatusException>(waiting.RejectPayment);
        Should.Throw<FundChargePaymentStatusException>(Started().ReturnPayment);
        Should.Throw<FundChargePaymentStatusException>(Paid().RejectPayment);
    }
}
