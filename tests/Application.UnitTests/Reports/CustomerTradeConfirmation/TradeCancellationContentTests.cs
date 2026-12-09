using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation.TradeConfirmationFixture;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation;

/// <summary>Trade-confirmation R23: the content of a trade cancellation notice, by the outcome of the break.</summary>
public class TradeCancellationContentTests
{
    // §1.1: the notice of A's buy, broken on 2026-12-11 and reversed.
    [Test]
    public void TheNoticeOfTheExample_PrintsItsLinesInOrder()
    {
        var content = Cancellation();

        (content.Title, content.FooterTitle, content.CheckFailure)
            .ShouldBe(("Trade Cancellation Notice", "Trade Cancellation Notice 3f2a9c41", (string?)null));
        Text(content).ShouldBe([
            "Customer: Ava Customer",
            "Account: Ava Custodial USD (USD)",
            "Reference: 3f2a9c41",
            "Generated: 2026-12-11 09:30 (UTC)",
            "The broker cancelled this trade on 2026-12-11.",
            "Reason given by the broker: Broken by the exchange",
            "# The trade as it was confirmed",
            "We bought for you: 10 ACME.SIM, Acme Corporation",
            "Price: 100.12 USD per unit",
            "Trade date: 2026-12-10",
            "Settlement date: 2026-12-12",
            "Booked to your account: 2026-12-10",
            "Broker reference: SIM-CN-0007",
            "Order: Buy 10 ACME.SIM, placed 2026-12-09",
            "Gross amount: 1,001.20 USD",
            "Brokerage: 5.00 USD",
            "Total paid from your account: 1,006.20 USD",
            "Brokerage is worked out on the whole order. When an order is filled in more than one trade, each confirmation shows the part charged with that trade.",
            "# What happened",
            "The entries of this trade were reversed on 2026-12-11. 1,006.20 USD was paid back into your account.",
            "Reference of the reversal: b81d4e27",
            "# About this document",
            "This tells you that the broker cancelled a trade Demo Wealth Limited had confirmed to you. It is not advice.",
            "This is what was known at 2026-12-11 09:30 (UTC).",
            "Check this against your own records. If it is not what you expect, tell Demo Wealth Limited.",
            "Questions: trades@demo.example",
            "The trade date and the settlement date are the broker's. Every other date is a UTC date."
        ]);
    }

    [Test]
    public void AReversedSell_SaysTheNetAmountWasTakenBack()
    {
        var sources = Broken(side: OrderSide.Sell, transaction: SellInNzd(), netCash: 654.24m, reversalNet: -654.24m)
            with { AccountCurrency = "NZD" };

        var text = Text(Cancellation(sources));

        text.ShouldContain("We sold for you: 4 ACME.SIM, Acme Corporation");
        text.ShouldContain("The entries of this trade were reversed on 2026-12-11. 654.24 NZD was taken back from your account.");
    }

    [Test]
    public void ABreakThatWasNotApplied_SaysTheEntriesAreStillInTheAccount()
    {
        var text = Text(Cancellation(Broken(FillBreakOutcome.NotApplied)));

        text.SkipWhile(line => line != "# What happened").Skip(1).First()
            .ShouldBe("The entries of this trade are still in your account. Demo Wealth Limited is correcting your account.");
        text.ShouldNotContain(line => line.StartsWith("Reference of the reversal"));
    }

    [Test]
    public void ABreakResolvedByHand_SaysTheAccountWasCorrectedWithOtherEntries()
    {
        var text = Text(Cancellation(Broken(FillBreakOutcome.ResolvedByHand)));

        text.SkipWhile(line => line != "# What happened").Skip(1).First()
            .ShouldBe("The entries of this trade were not reversed. Demo Wealth Limited has corrected your account with other entries.");
    }

    [Test]
    public void ABreakWithNoReason_HasNoReasonLine()
    {
        var text = Text(Cancellation(Broken(reason: null)));

        text.ShouldContain("The broker cancelled this trade on 2026-12-11.");
        text.ShouldNotContain(line => line.StartsWith("Reason given by the broker"));
    }
}
