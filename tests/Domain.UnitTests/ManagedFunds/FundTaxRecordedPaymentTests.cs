using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R29 (docs/features/fund-tax.md): the bank's line that paid the tax of a quarter, and what it posts.</summary>
public class FundTaxRecordedPaymentTests
{
    private static readonly DateOnly PaidOn = new(2028, 1, 20);

    private static BankStatementLine Line(
        BankLineDirection direction, decimal amount, string currency = "NZD", string? text = "PIE 2028 Q3", string? returnOf = null)
    {
        var line = BankStatementLine.Receive(
            DealingFixtures.TenantId, 9, "simulator", "w-L31", PaidOn, direction, amount, currency, "Inland Revenue", "****1100", text, At,
            returnOfOutsideId: returnOf);
        line.Id = 50;
        return line;
    }

    /// <summary>A debit line that no payment of the platform explains.</summary>
    private static BankStatementLine Debit(decimal amount = 120.53m, string currency = "NZD", string? text = "PIE 2028 Q3")
    {
        var line = Line(BankLineDirection.Debit, amount, currency, text);
        line.MarkUnknown(UnmatchedReason.UnknownPayment);
        return line;
    }

    private static BankStatementLine Credit(decimal amount = 51.87m, string? returnOf = null)
    {
        var line = Line(BankLineDirection.Credit, amount, returnOf: returnOf);
        line.MarkUnmatched(UnmatchedReason.NoReference);
        return line;
    }

    private static FundTaxPayment PaymentOf(FundTaxQuarter quarter, BankStatementLine line) =>
        FundTaxPayment.Of(line, [new FundTaxSettlement(quarter, quarter.Outstanding)], null);

    [Test]
    public void TheTax_IsATransferOutOfTheFund_WithTheBanksText()
    {
        var quarter = Applied();
        var payment = PaymentOf(quarter, Debit());

        var posted = Transaction.PostFundTaxPayment(DealingFixtures.FundAccount(), payment, Debit(), At);

        (posted.TenantId, posted.Type, posted.BookedAt, posted.Memo, posted.Source)
            .ShouldBe((quarter.TenantId, TransactionType.TransferOut, At, "PIE tax", TransactionSource.FundTaxPayment(payment.PublicId)));
        var cash = posted.CashLegs.ShouldHaveSingleItem();
        (cash.AccountId, cash.Role, cash.Amount, cash.Currency).ShouldBe((12, CashLegRole.Principal, -120.53m, "NZD"));
        var detail = posted.PaymentDetail.ShouldNotBeNull();
        (detail.ValueDate, detail.PayeeName, detail.Reference).ShouldBe((PaidOn, "Inland Revenue", "PIE 2028 Q3"));
        posted.BankReceiptDetail.ShouldBeNull();
        posted.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<TransactionPosted>();

        // The reference of a payment has 18 characters, and the bank's text may have more.
        Transaction.PostFundTaxPayment(DealingFixtures.FundAccount(), payment, Debit(text: "PIE TAX 2028 QUARTER 3"), At)
            .PaymentDetail.ShouldNotBeNull().Reference.ShouldBeNull();
    }

    [Test]
    public void ARefund_IsATransferIn_WithTheBankReceipt()
    {
        var posted = Transaction.PostFundTaxPayment(DealingFixtures.FundAccount(), PaymentOf(AppliedCredits(), Credit()), Credit(), At);

        (posted.Type, posted.Memo, posted.CashLegs.Single().Amount, posted.PaymentDetail).ShouldBe((TransactionType.TransferIn, "PIE tax refund", 51.87m, null));
        posted.BankReceiptDetail.ShouldNotBeNull().PayerName.ShouldBe("Inland Revenue");
    }

    [Test]
    public void TheEntry_IsRefused_WhenTheLineOrTheAccountIsNotTheOne()
    {
        var (fund, payment) = (DealingFixtures.FundAccount(), PaymentOf(Applied(), Debit()));
        var other = Debit();
        other.Id = 51;
        foreach (var post in new Action[]
                 {
                     () => Transaction.PostFundTaxPayment(DealingFixtures.AccountOf(A), payment, Debit(), At),
                     () => Transaction.PostFundTaxPayment(fund, payment, Debit(100m), At),
                     () => Transaction.PostFundTaxPayment(fund, payment, Debit(currency: "USD"), At),
                     () => Transaction.PostFundTaxPayment(fund, payment, other, At)
                 })
        {
            Should.Throw<DomainException>(post);
        }
    }

    [Test]
    public void ALine_CanPayTheTax_WhenNothingExplainsIt()
    {
        Debit().CanPayFundTax(120.53m).ShouldBeTrue();
        Debit().CanPayFundTax(-51.87m).ShouldBeFalse();
        Credit().CanPayFundTax(-51.87m).ShouldBeTrue();
        Credit().CanPayFundTax(120.53m).ShouldBeFalse();
        Credit(returnOf: "w-L8").CanPayFundTax(-51.87m).ShouldBeFalse();
        Line(BankLineDirection.Debit, 120.53m).CanPayFundTax(120.53m).ShouldBeFalse();
    }

    [Test]
    public void TheMatchedLine_NamesThePayment_AndStaysMatched()
    {
        var line = Debit();

        line.MatchToFundTax(12, 801, 61, 41, At);

        (line.Status, line.MatchMethod, line.MatchedAccountId, line.MatchedTransactionId, line.FundTaxPaymentId, line.LastAction, line.LastActionByUserId)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.FundTaxPayment, 12, 801, 61, StatementLineAction.Matched, 41));
        line.CanPayFundTax(120.53m).ShouldBeFalse();
        Should.Throw<StatementLineStatusException>(() => line.MatchToFundTax(12, 801, 61, 41, At));
        Should.Throw<StatementLineStatusException>(line.EnsureCanUnmatch).Message.ShouldBe("This line is a payment out and cannot be unmatched.");

        var refund = Credit();
        refund.MatchToFundTax(12, 802, 61, 41, At);
        Should.Throw<StatementLineStatusException>(refund.EnsureCanUnmatch)
            .Message.ShouldBe("This line is the tax of a managed fund and cannot be unmatched.");
    }
}
