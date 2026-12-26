using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R23 to R26 (docs/features/fund-dealing.md): the money of a day is one payment per direction between
/// the Customers' bank account and that of the fund.</summary>
[Parallelizable]
public class DealingSettlementTests : TestBase
{
    [Test]
    public async Task ADayWithBothDirections_HasOneSettlementOfEach_AndItsInstructionsNameThem()
    {
        var world = await DealingWorld.CreateAsync();
        var first = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        var second = await DealingDb.ApplyAsync(world.FundId, world.CashId, 250.55m, Day(1));
        var redemption = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, Day(1));

        await world.Units.RunAsync(1);

        var settlements = await DealingSettlementDb.OfAsync(world.FundId);
        settlements.Select(row => (row.PricingDay, row.Direction, row.Currency.Trim(), row.Amount, row.Status, row.CreatedBy)).ShouldBe([
            (Day(1), DealingDirection.Applications, "NZD", 1_250.55m, DealingSettlementStatus.AwaitingPayment, "system"),
            (Day(1), DealingDirection.Redemptions, "NZD", 2_000m, DealingSettlementStatus.AwaitingPayment, "system")]);
        foreach (var (id, settlement) in new[] { (first, settlements[0]), (second, settlements[0]), (redemption, settlements[1]) })
        {
            (await DealingHttp.FindAsync(id)).DealingSettlementId.ShouldBe(settlement.Id);
        }

        // R24, R25: each pays from its own side, with a new instruction id and the settlement's reference.
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        foreach (var (settlement, payer) in new[] { (settlements[0], clientMoney), (settlements[1], fundBank) })
        {
            (settlement.ClientMoneyAccountId, settlement.FundBankAccountId).ShouldBe((clientMoney.Id, fundBank.Id));
            var payment = (await DealingSettlementDb.PaymentsAsync(settlement.Id)).ShouldHaveSingleItem();
            (payment.Kind, payment.Status, payment.ClientMoneyAccountId, payment.Amount, payment.Currency.Trim(), payment.Reference, payment.CreatedBy)
                .ShouldBe((OutgoingPaymentKind.DealingSettlement, OutgoingPaymentStatus.Pending, payer.Id, settlement.Amount, "NZD", settlement.Reference, "system"));
            payment.InstructionPublicId.ShouldBe(payment.PublicId);
        }
    }

    [Test]
    public async Task ADayWithNothingDealt_AndADayWhoseMoneyIs0_HaveNoSettlement()
    {
        var world = await DealingWorld.CreateAsync();
        var small = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 0.0001m, Day(1));

        await world.Units.RunAsync(2);

        var dealt = await DealingHttp.FindAsync(small);
        (dealt.Status, dealt.Amount, dealt.DealingSettlementId).ShouldBe((DealingInstructionStatus.Dealt, 0m, null));
        (await DealingSettlementDb.OfAsync(world.FundId)).ShouldBeEmpty();
    }

    /// <summary>R23: the settlement is stored all the same, and paid when a TenantAdmin asks for it.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task WithNoActiveBankAccountOnOneSide_ItFails_AndHasNoPayment(bool ofTheFund)
    {
        var world = await DealingWorld.CreateAsync();
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        await DealingSettlementDb.SetActiveAsync(ofTheFund ? fundBank.Id : clientMoney.Id, active: false);
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));

        await world.Units.RunAsync(1);

        var settlement = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        (settlement.Status, settlement.Failure, settlement.Amount)
            .ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.NoBankAccount, 1_000m));
        (settlement.ClientMoneyAccountId, settlement.FundBankAccountId)
            .ShouldBe((ofTheFund ? clientMoney.Id : null, ofTheFund ? null : fundBank.Id));
        (await DealingSettlementDb.PaymentsAsync(settlement.Id)).ShouldBeEmpty();
    }

    /// <summary>R25: the redemption is dealt whatever the fund has in cash. What it owes is reserved on its account from then
    /// on, with the payment and without.</summary>
    [Test]
    public async Task ARedemptionTheFundCannotPay_AwaitsItsCash_WhichIsReserved()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingSettlementDb.SpendAsync(world, 998_500m);
        var redemption = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 1_500m, Day(1));
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 1m, Day(2));

        await world.Units.RunAsync(1);

        var paid = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        (paid.Status, paid.Amount).ShouldBe((DealingSettlementStatus.AwaitingPayment, 1_500m));
        (await world.ReservedAsync(world.Units.CashAccountId)).Cash.ShouldBe(1_500m);

        // The 1,500.00 is being paid, so nothing is left for the next one.
        await world.Units.RunAsync(2);

        (await DealingHttp.FindAsync(redemption)).Status.ShouldBe(DealingInstructionStatus.Dealt);
        var waiting = (await DealingSettlementDb.OfAsync(world.FundId))[^1];
        (waiting.PricingDay, waiting.Status, waiting.Failure).ShouldBe((Day(2), DealingSettlementStatus.AwaitingCash, null));
        (await DealingSettlementDb.PaymentsAsync(waiting.Id)).ShouldBeEmpty();
        (await world.ReservedAsync(world.Units.CashAccountId)).Cash.ShouldBe(1_500m + waiting.Amount);
        (await world.ReservedAsync(world.CashId)).Cash.ShouldBe(0m);
    }

    /// <summary>R26: the bank gets the other bank account as the payee.</summary>
    [Test]
    public async Task TheSendStep_PaysTheOtherBankAccount_AndAcceptedChangesNoSettlement()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, Day(1));
        await world.Units.RunAsync(1);
        var settlements = await DealingSettlementDb.OfAsync(world.FundId);
        settlements.Count.ShouldBe(2);
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);

        await BankFeedHttp.SendAsync();

        var requests = BankFeedHttp.Payments.Requests;
        requests.Select(row => (row.TrustAccountNumber, row.Amount, row.Currency, row.Reference, row.Payee, row.ReturnOfOutsideId)).ShouldBe([
            (clientMoney.AccountNumber, 1_000m, "NZD", settlements[0].Reference, new BankPaymentPayee(fundBank.AccountNumber, fundBank.AccountName), null),
            (fundBank.AccountNumber, 2_000m, "NZD", settlements[1].Reference, new BankPaymentPayee(clientMoney.AccountNumber, clientMoney.AccountName), null)]);
        foreach (var (settlement, request) in settlements.Zip(requests))
        {
            var payment = (await DealingSettlementDb.PaymentsAsync(settlement.Id)).ShouldHaveSingleItem();
            (payment.Status, payment.Attempts, payment.InstructionPublicId).ShouldBe((OutgoingPaymentStatus.Accepted, 1, request.InstructionId));
            (await DealingSettlementDb.FindAsync(settlement.Id)).Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);
        }
    }

    [Test]
    public async Task ARefusedPayment_FailsTheSettlement_AndAFailedCallIsSentAgain()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await world.Units.RunAsync(1);
        var settlement = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();

        BankFeedHttp.Payments.Answer(BankPaymentResult.Failed(BankFeedFailure.Timeout));
        await BankFeedHttp.SendAsync();
        (await DealingSettlementDb.PaymentsAsync(settlement.Id)).Single().Status.ShouldBe(OutgoingPaymentStatus.Pending);
        (await DealingSettlementDb.FindAsync(settlement.Id)).Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);

        BankFeedHttp.Payments.Answer(BankPaymentResult.Rejected(PaymentRejectReason.Refused));
        await BankFeedHttp.SendAsync();

        BankFeedHttp.Payments.Requests.Select(row => row.InstructionId).Distinct().ShouldHaveSingleItem();
        var payment = (await DealingSettlementDb.PaymentsAsync(settlement.Id)).Single();
        (payment.Status, payment.RejectReason, payment.Attempts).ShouldBe((OutgoingPaymentStatus.Rejected, PaymentRejectReason.Refused, 2));
        var failed = await DealingSettlementDb.FindAsync(settlement.Id);
        (failed.Status, failed.Failure).ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.PaymentRejected));
    }
}
