using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund dealing R23 to R29 (docs/features/fund-dealing.md): the settlement of a pricing day and a direction, paid,
/// received, refused and returned.</summary>
public class DealingSettlementTests
{
    private const int ClientMoney = 41;
    private const int FundBank = 42;
    private static readonly DateTimeOffset Later = Run.AddMinutes(5);

    private readonly ManagedFund _fund = Fund();

    private static ClientMoneyAccount Bank(int id, int? fundId = null, Currency? currency = null, int tenantId = DealingFixtures.TenantId)
    {
        var bank = ClientMoneyAccount.Create(tenantId, currency ?? Nzd, "Simulated Bank", $"Account {id}", $"02-0000-{id}", "sim", managedFundId: fundId);
        bank.Id = id;
        return bank;
    }

    private static ClientMoneyAccount OfCustomers() => Bank(ClientMoney);

    private static ClientMoneyAccount OfFund() => Bank(FundBank, FundId);

    private DealingSettlement Applications(decimal amount = 10_000m) =>
        DealingSettlement.ForApplications(_fund, Monday, amount, OfCustomers(), OfFund());

    private DealingSettlement Redemptions() =>
        DealingSettlement.ForRedemptions(_fund, Tuesday, 13_395.06m, OfCustomers(), OfFund());

    [Test]
    public void TheApplicationsOfADay_ArePaidAtOnce_ByTheCustomersPool()
    {
        var settlement = Applications();

        (settlement.TenantId, settlement.ManagedFundId, settlement.PricingDay, settlement.Direction, settlement.Currency, settlement.Amount)
            .ShouldBe((DealingFixtures.TenantId, FundId, Monday, DealingDirection.Applications, "NZD", 10_000m));
        (settlement.Status, settlement.Failure, settlement.PaidAt, settlement.ReceivedAt)
            .ShouldBe((DealingSettlementStatus.AwaitingPayment, null, null, null));
        (settlement.ClientMoneyAccountId, settlement.FundBankAccountId).ShouldBe((ClientMoney, FundBank));
        (settlement.PayingAccountId, settlement.ReceivingAccountId).ShouldBe((ClientMoney, FundBank));
        settlement.IsCompleted.ShouldBeFalse();
    }

    [Test]
    public void TheRedemptionsOfADay_AwaitTheFundsCash_AndArePaidByTheFund()
    {
        var settlement = Redemptions();

        (settlement.Direction, settlement.Status, settlement.PayingAccountId, settlement.ReceivingAccountId)
            .ShouldBe((DealingDirection.Redemptions, DealingSettlementStatus.AwaitingCash, FundBank, ClientMoney));

        settlement.StartPayment(OfCustomers(), OfFund());
        settlement.Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);
    }

    /// <summary>R23: <c>DS-</c> and the first 12 characters of the PublicId, which a bank takes as a payment reference.</summary>
    [Test]
    public void TheReference_IsMadeFromThePublicId()
    {
        var settlement = Applications();

        settlement.Reference.ShouldBe("DS-" + settlement.PublicId.ToString("N")[..12].ToUpperInvariant());
        Withdrawal.IsValidReference(settlement.Reference).ShouldBeTrue();
        Applications().Reference.ShouldNotBe(settlement.Reference);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void ASettlementOfNothing_IsNotStored(decimal amount) => Should.Throw<DomainException>(() => Applications(amount));

    /// <summary>R23: with no active bank account on a side it failed before it started, and it can be paid once there is
    /// one.</summary>
    [Test]
    public void WithoutABankAccount_ItHasFailed_UntilThereIsOne()
    {
        DealingSettlement[] settlements =
        [
            DealingSettlement.ForApplications(_fund, Monday, 1m, null, OfFund()),
            DealingSettlement.ForApplications(_fund, Monday, 1m, OfCustomers(), null),
            DealingSettlement.ForRedemptions(_fund, Monday, 1m, null, null)
        ];

        foreach (var settlement in settlements)
        {
            (settlement.Status, settlement.Failure).ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.NoBankAccount));

            settlement.StartPayment(OfCustomers(), OfFund());

            (settlement.Status, settlement.Failure, settlement.ClientMoneyAccountId, settlement.FundBankAccountId)
                .ShouldBe((DealingSettlementStatus.AwaitingPayment, null, ClientMoney, FundBank));
        }
    }

    [Test]
    public void ABankAccount_IsOfItsPool_InTheBaseCurrency()
    {
        Should.Throw<DomainException>(() => DealingSettlement.ForApplications(_fund, Monday, 1m, OfFund(), OfFund()));
        Should.Throw<DomainException>(() => DealingSettlement.ForApplications(_fund, Monday, 1m, OfCustomers(), OfCustomers()));
        Should.Throw<DomainException>(() => DealingSettlement.ForApplications(_fund, Monday, 1m, OfCustomers(), Bank(43, 99)));
        Should.Throw<DomainException>(() => DealingSettlement.ForApplications(_fund, Monday, 1m, Bank(44, tenantId: 8), OfFund()));
        var usd = Currency.Create("USD", "US Dollar", 2);
        Should.Throw<DomainException>(() => DealingSettlement.ForApplications(_fund, Monday, 1m, Bank(45, currency: usd), OfFund()));
        Should.Throw<DomainException>(() => Redemptions().StartPayment(OfFund(), OfCustomers()));
    }

    [Test]
    public void ItIsCompleted_WhenItIsPaidAndReceived()
    {
        var settlement = Applications();

        settlement.MarkPaid(Run);
        (settlement.Status, settlement.PaidAt, settlement.ReceivedAt).ShouldBe((DealingSettlementStatus.AwaitingReceipt, Run, null));

        settlement.MarkReceived(Later);
        (settlement.Status, settlement.PaidAt, settlement.ReceivedAt, settlement.IsCompleted)
            .ShouldBe((DealingSettlementStatus.Completed, Run, Later, true));
    }

    /// <summary>R28: the two lines may arrive in either order.</summary>
    [Test]
    public void ItIsCompleted_AlsoWhenItIsReceivedFirst()
    {
        var settlement = Applications();

        settlement.MarkReceived(Run);
        (settlement.Status, settlement.PaidAt, settlement.ReceivedAt).ShouldBe((DealingSettlementStatus.AwaitingPayment, null, Run));

        settlement.MarkPaid(Later);
        (settlement.Status, settlement.PaidAt, settlement.ReceivedAt).ShouldBe((DealingSettlementStatus.Completed, Later, Run));
    }

    [Test]
    public void ItIsPaidOnce_AndReceivedOnce()
    {
        var settlement = Applications();
        settlement.MarkPaid(Run);
        Should.Throw<DealingSettlementStatusException>(() => settlement.MarkPaid(Later));
        settlement.MarkReceived(Run);
        Should.Throw<DealingSettlementStatusException>(() => settlement.MarkReceived(Later));
        Should.Throw<DealingSettlementStatusException>(() => Redemptions().MarkPaid(Run));
    }

    [Test]
    public void ARefusedPayment_CanBeMadeAgain()
    {
        var settlement = Applications();

        settlement.RejectPayment();
        (settlement.Status, settlement.Failure).ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.PaymentRejected));
        Should.Throw<DealingSettlementStatusException>(settlement.RejectPayment);

        settlement.StartPayment(OfCustomers(), OfFund());
        (settlement.Status, settlement.Failure).ShouldBe((DealingSettlementStatus.AwaitingPayment, null));
    }

    [Test]
    public void AReturnedPayment_WasNotMade()
    {
        var settlement = Applications();
        settlement.MarkPaid(Run);

        settlement.ReturnPayment();

        (settlement.Status, settlement.Failure, settlement.PaidAt)
            .ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.PaymentReturned, null));
        settlement.StartPayment(OfCustomers(), OfFund());
        settlement.Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);
    }

    /// <summary>R29: money that was received did not come back.</summary>
    [Test]
    public void AReturn_IsOfAPaymentThatWasMade_AndNotReceived()
    {
        Should.Throw<DealingSettlementStatusException>(Applications().ReturnPayment);

        var completed = Applications();
        completed.MarkPaid(Run);
        completed.MarkReceived(Later);
        Should.Throw<DealingSettlementStatusException>(completed.ReturnPayment);
        completed.IsCompleted.ShouldBeTrue();
    }

    /// <summary>R25: from <c>AwaitingCash</c> and <c>PaymentFailed</c> only.</summary>
    [Test]
    public void ItIsNotPaidAgain_WhileItsPaymentIsOpenOrMade()
    {
        var settlement = Applications();
        Should.Throw<DealingSettlementStatusException>(() => settlement.StartPayment(OfCustomers(), OfFund()))
            .Message.ShouldBe("This settlement is AwaitingPayment and cannot be paid again.");

        settlement.MarkPaid(Run);
        settlement.MarkReceived(Later);
        Should.Throw<DealingSettlementStatusException>(() => settlement.StartPayment(OfCustomers(), OfFund()))
            .Message.ShouldBe("This settlement is Completed and cannot be paid again.");
    }

    /// <summary>R24, R25: <c>Pending</c>, from the bank account that pays, with a new instruction id and the reference.</summary>
    [Test]
    public void ItsPayment_IsMadeFromTheSideThatPays_WithTheReference()
    {
        var applications = Saved(Applications());
        var redemptions = Saved(Redemptions());
        redemptions.StartPayment(OfCustomers(), OfFund());

        foreach (var (settlement, payer) in new[] { (applications, OfCustomers()), (redemptions, OfFund()) })
        {
            var payment = OutgoingPayment.ForDealingSettlement(settlement, payer);

            (payment.TenantId, payment.ClientMoneyAccountId, payment.Connection, payment.Kind, payment.DealingSettlementId)
                .ShouldBe((DealingFixtures.TenantId, payer.Id, payer.BankConnection, OutgoingPaymentKind.DealingSettlement, settlement.Id));
            (payment.WithdrawalId, payment.ReturnOfLineId, payment.TradeSettlementId).ShouldBe((null, null, null));
            (payment.Amount, payment.Currency, payment.Reference, payment.Status)
                .ShouldBe((settlement.Amount, "NZD", settlement.Reference, OutgoingPaymentStatus.Pending));
            payment.InstructionPublicId.ShouldBe(payment.PublicId);
            payment.PublicId.ShouldNotBe(settlement.PublicId);
        }
    }

    [Test]
    public void OnlyASettlementThatAwaitsItsPayment_IsPaid_AndFromItsOwnBankAccount()
    {
        Should.Throw<DomainException>(() => OutgoingPayment.ForDealingSettlement(Applications(), OfCustomers()));
        Should.Throw<DomainException>(() => OutgoingPayment.ForDealingSettlement(Saved(Applications()), OfFund()));
        Should.Throw<DomainException>(() => OutgoingPayment.ForDealingSettlement(Saved(Redemptions()), OfFund()));
    }

    /// <summary>R32: an asset until the fund has the money, or a liability until it has paid it.</summary>
    [Test]
    public void ItsLineOfAFundValuation_IsWhatTheFundIsOwed_OrOwes()
    {
        var fold = FundValuationRules.Fold(10_000m, "NZD", "NZD", 2, null, Tuesday);
        var receivable = FundValuationLine.ForSettlement(Saved(Applications()), 12, fold);
        var payable = FundValuationLine.ForSettlement(
            Saved(Redemptions()), 12, FundValuationRules.Fold(13_395.06m, "NZD", "NZD", 2, null, Tuesday));

        (receivable.Kind, receivable.Side, receivable.AccountId, receivable.DealingSettlementId, receivable.Currency, receivable.Value)
            .ShouldBe((FundValuationLineKind.ApplicationsReceivable, FundValuationLineSide.Asset, 12, 60, "NZD", 10_000m));
        (payable.Kind, payable.Side, payable.Amount, payable.Value, payable.StoredValuationId, payable.CorporateActionEntitlementId)
            .ShouldBe((FundValuationLineKind.RedemptionsPayable, FundValuationLineSide.Liability, 13_395.06m, 13_395.06m, null, null));
    }

    private static DealingSettlement Saved(DealingSettlement settlement)
    {
        settlement.Id = 60;
        return settlement;
    }
}
