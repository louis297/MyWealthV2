using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.UnitTests.AdvisoryFees;
using MyWealthV2.Domain.UnitTests.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundChargeFixtures;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Fund charges R30 (docs/features/fund-charges.md): <c>Transaction.PostFundCharge</c>, the <c>Fee</c> a fund pays the
/// firm, and which kinds of fee an Account may have.</summary>
public class TransactionFundChargeTests
{
    private static readonly BankPayment ToTheFirm = new(new DateOnly(2027, 4, 2), "FC-2B7D90A4C1E6", "Demo Wealth Limited", "****9031");

    private static FundChargePayment OfExpense() => FundChargePayment.ForExpense(
        DealingFixtures.Fund(), Expense(), new FundChargePeriod(First, new DateOnly(2027, 4, 6), 37, 740m), 740.00m, Alex);

    [Test]
    public void TheSource_NeedsThePaymentsId_AndKeepsIt()
    {
        var id = Guid.NewGuid();

        var source = TransactionSource.FundChargePayment(id);

        (source.Kind, source.PublicId).ShouldBe((TransactionSourceKind.FundChargePayment, id));
        Should.Throw<DomainException>(() => TransactionSource.FundChargePayment(Guid.Empty));
    }

    [Test]
    public void TheManagementFee_IsOneFeeLeg_OnTheAccountOfTheFund()
    {
        var payment = FeeOfMarch();
        payment.Id = 81;

        var posted = Transaction.PostFundCharge(DealingFixtures.FundAccount(), payment, null, PaidAt, ToTheFirm);

        (posted.TenantId, posted.Type, posted.Memo, posted.BookedAt, posted.Reference)
            .ShouldBe((DealingFixtures.TenantId, TransactionType.Fee, "Management fee", PaidAt, null));
        posted.Source.ShouldBe(TransactionSource.FundChargePayment(payment.PublicId));
        posted.SecurityLegs.ShouldBeEmpty();
        var leg = posted.CashLegs.ShouldHaveSingleItem();
        (leg.AccountId, leg.Amount, leg.Role, leg.Currency).ShouldBe((12, -930.24m, CashLegRole.Fee, "NZD"));
        var detail = leg.FeeDetail!;
        (detail.Kind, detail.BasisAmount, detail.FeeAmount, detail.Currency).ShouldBe((FeeKind.Management, 1_095_279.0323m, 930.24m, "NZD"));
        (detail.FundChargePaymentId, detail.TradeFeeScheduleId, detail.AdvisoryFeeChargeId).ShouldBe((81, null, null));
        posted.FeeDetails.ShouldBe([detail]);
        (posted.PaymentDetail!.PayeeName, posted.PaymentDetail.Reference).ShouldBe(("Demo Wealth Limited", "FC-2B7D90A4C1E6"));
        posted.DomainEvents.ShouldHaveSingleItem();
    }

    [Test]
    public void AnExpense_HasItsAmountAsTheBasis()
    {
        var posted = Transaction.PostFundCharge(DealingFixtures.FundAccount(), OfExpense(), Expense(), PaidAt, ToTheFirm);

        (posted.Memo, posted.CashLegs.Single().Amount).ShouldBe(("Fund expense", -740.00m));
        var detail = posted.FeeDetails.ShouldHaveSingleItem();
        (detail.Kind, detail.BasisAmount, detail.FeeAmount).ShouldBe((FeeKind.FundExpense, 7_320.00m, 740.00m));
    }

    /// <summary>R29: the Reversal of a payment that came back keeps what the fee was for.</summary>
    [Test]
    public void ItsReversal_CopiesTheFeeDetail()
    {
        var payment = FeeOfMarch();
        payment.Id = 81;
        var posted = Transaction.PostFundCharge(DealingFixtures.FundAccount(), payment, null, PaidAt, ToTheFirm);

        var back = posted.Reverse(
            TransactionSource.FundChargePayment(payment.PublicId), PaidAt.AddDays(1), new Dictionary<int, decimal> { [12] = 0m });

        (back.Type, back.Source, back.CashLegs.Single().Amount).ShouldBe((TransactionType.Reversal, posted.Source, 930.24m));
        var detail = back.CashLegs.Single().FeeDetail!;
        (detail.Kind, detail.FundChargePaymentId, detail.BasisAmount).ShouldBe((FeeKind.Management, 81, 1_095_279.0323m));
    }

    [Test]
    public void OnlyTheAccountOfItsFund_InItsCurrency_PaysACharge()
    {
        var custodial = DealingFixtures.AccountOf();
        var ofAnotherFund = Account.CreateForFund(
            DealingFixtures.TenantId, 99, "Other fund NZD", DealingFixtures.Nzd, AdvisoryFeeAccrualTests.Reference());
        var ofAnotherTenant = Account.CreateForFund(
            DealingFixtures.TenantId + 1, DealingFixtures.FundId, "Other firm NZD", DealingFixtures.Nzd, AdvisoryFeeAccrualTests.Reference());
        var inDollars = Account.CreateForFund(
            DealingFixtures.TenantId, DealingFixtures.FundId, "North Balanced Fund USD", Currency.Create("USD", "US Dollar", 2),
            AdvisoryFeeAccrualTests.Reference());

        foreach (var account in new[] { custodial, ofAnotherFund, ofAnotherTenant, inDollars })
        {
            Should.Throw<DomainException>(() => Transaction.PostFundCharge(account, FeeOfMarch(), null, PaidAt, ToTheFirm))
                .Message.ShouldBe("A fund charge is paid from the account of its fund in the base currency.");
        }
    }

    [Test]
    public void ThePaymentOfAnExpense_NeedsThatExpense()
    {
        var other = Expense();
        other.Id = ExpenseId + 1;

        Should.Throw<DomainException>(() => Transaction.PostFundCharge(DealingFixtures.FundAccount(), OfExpense(), null, PaidAt, ToTheFirm));
        Should.Throw<DomainException>(() => Transaction.PostFundCharge(DealingFixtures.FundAccount(), OfExpense(), other, PaidAt, ToTheFirm));
        Should.Throw<DomainException>(() => Transaction.PostFundCharge(DealingFixtures.FundAccount(), FeeOfMarch(), Expense(), PaidAt, ToTheFirm))
            .Message.ShouldBe("The payment of an expense is posted with its expense, and that of a management fee with none.");
    }

    /// <summary>R30, R42: a fund account is charged no advisory fee.</summary>
    [Test]
    public void AnAdvisoryFee_OnAFundAccount_IsRefused()
    {
        var customer = AdvisoryFeeAccrualTests.Custodial(DealingFixtures.TenantId, DealingFixtures.Nzd);
        var schedule = AdvisoryFeeSchedule.Create(
            DealingFixtures.TenantId, DealingFixtures.Nzd, First, AdvisoryFeeScheduleTests.S1, new DateOnly(2027, 2, 1));
        var valuation = StoredValuation.From(
            DealingFixtures.TenantId, customer.Id, new AccountValuation(First, "NZD", 800_000m, [], 0m, 800_000m, true, 0), 9, PaidAt);
        var charge = AdvisoryFeeCharge.Bill(customer, [AdvisoryFeeAccrual.From(customer, valuation, schedule, 7, PaidAt)!], 7, 2, PaidAt)!;
        var fund = Account.CreateForFund(
            DealingFixtures.TenantId, DealingFixtures.FundId, "North Balanced Fund NZD", DealingFixtures.Nzd, AdvisoryFeeAccrualTests.Reference());

        Should.Throw<DomainException>(() => Transaction.PostAdvisoryFee(
                fund, 2, charge, charge.Unpaid, PaidAt, TransactionSource.AdvisoryFeeRun(Guid.NewGuid())))
            .Message.ShouldBe("A fund account is charged no advisory fee.");
    }

    [Test]
    public void ItIsNotReversedByHand() =>
        CustodyRules.AllowsHandReverse(CustodyMode.Custodial, TransactionSourceKind.FundChargePayment).ShouldBeFalse();

    /// <summary>R30: a cost of the account, and no flow of its performance.</summary>
    [TestCase(FeeKind.Management)]
    [TestCase(FeeKind.FundExpense)]
    public void ToThePerformanceOfTheFundAccount_ItIsNothing(FeeKind kind) =>
        LegEffects.OfCash(TransactionType.Fee, CashLegRole.Fee, null, kind, null).ShouldBe(LegEffect.None);
}
