using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundChargeFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund charges R26, R28 and R29 (docs/features/fund-charges.md): the outgoing payment of a fund charge, and the
/// statement lines of its money.</summary>
public class FundChargeMoneyTests
{
    private static FundChargePayment Started()
    {
        var payment = FeeOfMarch();
        payment.Id = 81;
        payment.StartPayment(FundBank(), FirmBank());
        return payment;
    }

    private static BankStatementLine Line(BankLineDirection direction)
    {
        var line = BankStatementLine.Receive(
            DealingFixtures.TenantId, FundBankId, "sim", "w-L9", new DateOnly(2027, 4, 2), direction, 930.24m, "NZD", "Demo Wealth Limited",
            "****9031", "FC-2B7D90A4C1E6", PaidAt);
        line.Id = 50;
        return line;
    }

    [Test]
    public void TheOutgoingPayment_IsFromTheFundBankAccount_WithTheReferenceOfThePayment()
    {
        var payment = Started();

        var outgoing = OutgoingPayment.ForFundCharge(payment, FundBank());

        (outgoing.TenantId, outgoing.ClientMoneyAccountId, outgoing.Connection, outgoing.Kind, outgoing.Status)
            .ShouldBe((DealingFixtures.TenantId, FundBankId, "sim", OutgoingPaymentKind.FundCharge, OutgoingPaymentStatus.Pending));
        (outgoing.FundChargePaymentId, outgoing.Amount, outgoing.Currency, outgoing.Reference).ShouldBe((81, 930.24m, "NZD", payment.Reference));
        (outgoing.WithdrawalId, outgoing.ReturnOfLineId, outgoing.TradeSettlementId, outgoing.DealingSettlementId).ShouldBe((null, null, null, null));
        outgoing.InstructionPublicId.ShouldBe(outgoing.PublicId);
        outgoing.PublicId.ShouldNotBe(payment.PublicId);
    }

    [Test]
    public void OnlyAStartedPayment_ThatIsSaved_HasOne_FromItsOwnBankAccount()
    {
        var unsaved = FeeOfMarch();
        unsaved.StartPayment(FundBank(), FirmBank());
        Should.Throw<DomainException>(() => OutgoingPayment.ForFundCharge(unsaved, FundBank()))
            .Message.ShouldBe("The fund charge payment must be saved first.");

        var waiting = FeeOfMarch();
        waiting.Id = 82;
        waiting.WaitForCash(FundBank(), FirmBank());
        Should.Throw<DomainException>(() => OutgoingPayment.ForFundCharge(waiting, FundBank()))
            .Message.ShouldBe("Only a fund charge payment that awaits its payment is paid.");

        var other = FundBank();
        other.Id = FundBankId + 9;
        Should.Throw<DomainException>(() => OutgoingPayment.ForFundCharge(Started(), other))
            .Message.ShouldBe("The bank account must be the one that pays the fund charge.");
    }

    [Test]
    public void TheDebitLine_NamesTheFundAccount_TheTransactionAndThePayment()
    {
        var line = Line(BankLineDirection.Debit);

        line.MarkFundCharge(12, 71, 81, PaidAt);

        (line.Status, line.MatchMethod, line.MatchedAt).ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.FundCharge, PaidAt));
        (line.MatchedAccountId, line.MatchedTransactionId, line.FundChargePaymentId, line.DealingSettlementId).ShouldBe((12, 71, 81, null));
        Should.Throw<DomainException>(() => line.MarkFundCharge(12, 71, 81, PaidAt));
        Should.Throw<DomainException>(() => Line(BankLineDirection.Credit).MarkFundCharge(12, 71, 81, PaidAt));
    }

    [Test]
    public void TheReturn_IsACreditLine_ThatNamesTheReversalAndTheDebitLine()
    {
        var line = Line(BankLineDirection.Credit);

        line.MarkFundChargeReturn(12, 72, 81, 49, PaidAt);

        (line.Status, line.MatchMethod, line.RelatedLineId).ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.PaymentReturn, 49));
        (line.MatchedAccountId, line.MatchedTransactionId, line.FundChargePaymentId).ShouldBe((12, 72, 81));
        Should.Throw<StatementLineStatusException>(line.EnsureCanUnmatch).Message.ShouldBe("This line returned a payment and cannot be unmatched.");
        Should.Throw<DomainException>(() => Line(BankLineDirection.Debit).MarkFundChargeReturn(12, 72, 81, 49, PaidAt));
    }
}
