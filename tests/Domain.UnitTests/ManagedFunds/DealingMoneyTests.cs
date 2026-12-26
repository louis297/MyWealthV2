using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund dealing R27 to R29 (docs/features/fund-dealing.md): the statement lines of a dealing settlement, and what it
/// writes on the account of the fund.</summary>
public class DealingMoneyTests
{
    private static readonly Guid Settlement = Guid.NewGuid();
    private static readonly BankReceipt Receipt = new(Tuesday, "DS-8A41C09D2E7B", "Client money", "****7702");
    private static readonly BankPayment Payment = new(Tuesday, "DS-8A41C09D2E7B", "Client money", "****7702");

    private static BankStatementLine Line(BankLineDirection direction)
    {
        var line = BankStatementLine.Receive(
            DealingFixtures.TenantId, 40, "simulator", "w-L8", Tuesday, direction, 1_000m, "NZD", "Client money", "****7702", "DS-8A41C09D2E7B", Run);
        line.Id = 50;
        return line;
    }

    [Test]
    public void ALineOfASettlement_NamesIt_WithNoAccountAndNoTransaction([Values] BankLineDirection direction)
    {
        var line = Line(direction);

        line.MarkDealingSettlement(60, Run);

        (line.Status, line.MatchMethod, line.MatchedAt, line.DealingSettlementId)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.DealingSettlement, Run, 60));
        (line.MatchedAccountId, line.MatchedTransactionId, line.TradeSettlementId).ShouldBe((null, null, null));
        Should.Throw<DomainException>(() => line.MarkDealingSettlement(60, Run));
    }

    [Test]
    public void ALineOfASettlement_CannotBeUnmatched()
    {
        var line = Line(BankLineDirection.Credit);
        line.MarkDealingSettlement(60, Run);

        Should.Throw<StatementLineStatusException>(line.EnsureCanUnmatch)
            .Message.ShouldBe("This line is the money of a dealing settlement and cannot be unmatched.");
    }

    [Test]
    public void AReturn_IsACreditLine_ThatNamesTheSettlementAndTheDebitLine()
    {
        var line = Line(BankLineDirection.Credit);

        line.MarkDealingSettlementReturn(60, 49, Run);

        (line.MatchMethod, line.DealingSettlementId, line.RelatedLineId).ShouldBe((StatementLineMatchMethod.PaymentReturn, 60, 49));
        Should.Throw<DomainException>(() => Line(BankLineDirection.Debit).MarkDealingSettlementReturn(60, 49, Run));
    }

    [Test]
    public void TheFund_ReceivesTheMoneyOfItsApplications()
    {
        var posted = Transaction.PostDealingReceipt(
            DealingFixtures.TenantId, 12, "NZD", 1_000m, Run, TransactionSource.DealingSettlement(Settlement), Receipt);

        (posted.Type, posted.Memo, posted.BookedAt, posted.SourceKind, posted.SourcePublicId, posted.Reference)
            .ShouldBe((TransactionType.TransferIn, "Applications", Run, TransactionSourceKind.DealingSettlement, Settlement, null));
        var leg = posted.CashLegs.ShouldHaveSingleItem();
        (leg.AccountId, leg.Amount, leg.Role).ShouldBe((12, 1_000m, CashLegRole.Principal));
        (posted.BankReceiptDetail!.PayerName, posted.PaymentDetail).ShouldBe(("Client money", null));
    }

    [Test]
    public void TheFund_PaysTheMoneyOfItsRedemptions_AndGetsItBackByAReversal()
    {
        var posted = Transaction.PostDealingPayment(
            DealingFixtures.TenantId, 12, "NZD", 1_000m, Run, TransactionSource.DealingSettlement(Settlement), Payment);

        (posted.Type, posted.Memo, posted.CashLegs.Single().Amount).ShouldBe((TransactionType.TransferOut, "Redemptions", -1_000m));
        (posted.PaymentDetail!.PayeeName, posted.BankReceiptDetail).ShouldBe(("Client money", null));

        var back = posted.Reverse(TransactionSource.DealingSettlement(Settlement), Run, new Dictionary<int, decimal> { [12] = 0m });
        (back.Type, back.CashLegs.Single().Amount).ShouldBe((TransactionType.Reversal, 1_000m));
    }

    [Test]
    public void ItsMoney_IsAbove0_AndComesFromTheSettlement()
    {
        Should.Throw<DomainException>(() => Transaction.PostDealingReceipt(
            DealingFixtures.TenantId, 12, "NZD", 0m, Run, TransactionSource.DealingSettlement(Settlement), Receipt));
        Should.Throw<DomainException>(() => Transaction.PostDealingPayment(
            DealingFixtures.TenantId, 12, "NZD", 1_000m, Run, TransactionSource.Manual, Payment));
    }
}
