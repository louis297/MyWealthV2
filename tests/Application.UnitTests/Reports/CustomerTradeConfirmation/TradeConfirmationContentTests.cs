using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation.TradeConfirmationFixture;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation;

/// <summary>Trade-confirmation R17–R22, R24: the content of a confirmation.</summary>
public class TradeConfirmationContentTests
{
    private const string Brokerage =
        "Brokerage is worked out on the whole order. When an order is filled in more than one trade, each confirmation shows the part charged with that trade.";

    private static readonly string[] About =
    [
        "# About this document",
        "This confirms a trade Demo Wealth Limited made for you through its broker. It is not advice.",
        "The cash and the securities of this trade are in your account from the day it was booked. Cash from a sale can be withdrawn once the trade has settled.",
        "Check this against your own records. If it is not what you expect, tell Demo Wealth Limited.",
        "Questions: trades@demo.example",
        "The trade date and the settlement date are the broker's. Every other date is a UTC date."
    ];

    // §1.1: A's confirmation, every line in its order, amounts without a sign.
    [Test]
    public void TheBuyOfTheExample_PrintsItsLinesInOrder()
    {
        var content = Confirmation();

        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street", "Wellington 6011", "Questions: trades@demo.example"]);
        (content.Title, content.CustomerName, content.FooterTitle, content.CheckFailure)
            .ShouldBe(("Trade Confirmation", "Ava Customer", "Trade Confirmation 3f2a9c41", (string?)null));
        Text(content).ShouldBe([
            "Customer: Ava Customer",
            "Account: Ava Custodial USD (USD)",
            "Reference: 3f2a9c41",
            "Generated: 2026-12-10 10:00 (UTC)",
            "# The trade",
            "We bought for you: 10 ACME.SIM, Acme Corporation",
            "Price: 100.12 USD per unit",
            "Trade date: 2026-12-10",
            "Settlement date: 2026-12-12",
            "Booked to your account: 2026-12-10",
            "Broker reference: SIM-CN-0007",
            "Order: Buy 10 ACME.SIM, placed 2026-12-09",
            "# The amounts",
            "Gross amount: 1,001.20 USD",
            "Brokerage: 5.00 USD",
            "Total paid from your account: 1,006.20 USD",
            Brokerage,
            .. About
        ]);
    }

    // R20, R21: a sale on an NZD account of an Instrument quoted in USD, with its FX detail.
    [Test]
    public void ASellInAnotherCurrency_PrintsSoldTheNetPaidIntoTheAccount_AndTheRate()
    {
        var content = Confirmation(Sources(SellInNzd(), OrderSide.Sell, "NZD", netCash: 654.24m));

        var text = Text(content);
        text.ShouldContain("We sold for you: 4 ACME.SIM, Acme Corporation");
        text.ShouldContain("Price: 100.12 USD per unit");
        text.ShouldContain("Order: Sell 10 ACME.SIM, placed 2026-12-09");
        text.SkipWhile(line => line != "# The amounts").Take(6).ShouldBe([
            "# The amounts",
            "Gross amount: 662.51 NZD",
            "Brokerage: 8.27 NZD",
            "Net amount paid into your account: 654.24 NZD",
            "The price is in USD. The amounts were converted to NZD at 1.6543, the rate of 2026-12-09.",
            Brokerage
        ]);
        content.CheckFailure.ShouldBeNull();
    }

    // R21: no Fee leg.
    [Test]
    public void AFillWithNoFeeLeg_PrintsNone_AndNoSentenceAboutBrokerage()
    {
        var content = Confirmation(Sources(Buy(fee: null), netCash: -1001.20m));

        var text = Text(content);
        text.ShouldContain("Brokerage: None");
        text.ShouldContain("Total paid from your account: 1,001.20 USD");
        text.ShouldNotContain(Brokerage);
        content.CheckFailure.ShouldBeNull();
    }

    // R20: an order of a rebalance.
    [Test]
    public void AFillOfARebalanceOrder_SaysItIsPartOfARebalance()
    {
        var text = Text(Confirmation(Sources(ofRebalance: true)));

        text.SkipWhile(line => !line.StartsWith("Order:")).Take(2)
            .ShouldBe(["Order: Buy 10 ACME.SIM, placed 2026-12-09", "This trade is part of a rebalance of your portfolio."]);
        Text(Confirmation()).ShouldNotContain("This trade is part of a rebalance of your portfolio.");
    }

    // R20: no broker reference, no line.
    [Test]
    public void NoBrokerReference_LeavesTheLineOut()
    {
        var text = Text(Confirmation(Sources(Buy(brokerReference: null))));

        text.ShouldNotContain(line => line.StartsWith("Broker reference"));
        text.ShouldContain("Booked to your account: 2026-12-10");
    }

    // R20: a quantity and a price with up to 8 decimal places and no trailing zeros.
    [Test]
    public void AQuantityAndAPrice_KeepUpTo8DecimalPlaces_WithoutTrailingZeros()
    {
        var odd = Buy() with { Quantity = 0.12345678m, Price = 1234.5000m };

        var text = Text(Confirmation(Sources(odd)));

        text.ShouldContain("We bought for you: 0.12345678 ACME.SIM, Acme Corporation");
        text.ShouldContain("Price: 1,234.5 USD per unit");
    }

    // R22: the firm's first line is the Tenant's name when no name is set; no contact line, none printed.
    [Test]
    public void NoFirmName_IsTheTenantsName_AndNoContactLine_PrintsNone()
    {
        var content = Confirmation(Sources(firm: new FirmDetails(null, null, null, null)));

        content.FirmBlock.ShouldBe(["Demo Advisory"]);
        Text(content).TakeLast(3).ShouldBe([
            "The cash and the securities of this trade are in your account from the day it was booked. Cash from a sale can be withdrawn once the trade has settled.",
            "Check this against your own records. If it is not what you expect, tell Demo Advisory.",
            "The trade date and the settlement date are the broker's. Every other date is a UTC date."
        ]);
    }

    // R17: the gross amount and the brokerage, with their signs, add up to the net cash of the fill, to the cent.
    [TestCase(-1006.21)]
    [TestCase(1006.20)]
    public void FiguresThatDoNotAddUp_AreACheckFailure(double netCash)
    {
        Confirmation(Sources(netCash: (decimal)netCash)).CheckFailure
            .ShouldBe("The gross amount and the brokerage of this trade do not add up to its net amount.");
    }

    [Test]
    public void AFillWithNoNetCash_IsACheckFailure()
    {
        Confirmation(Sources(netCash: null)).CheckFailure
            .ShouldBe("The gross amount and the brokerage of this trade do not add up to its net amount.");
    }

    // R18: built again, the same content apart from the time of generation.
    [Test]
    public void BuiltTwice_IsTheSame_ApartFromTheGenerationTime()
    {
        var first = Confirmation();
        var again = TradeConfirmationReport.Build(Sources(), TradeDocuments.Confirmation, GeneratedAt.AddDays(30), GeneratedAt.AddDays(30));

        Text(again).Where(line => !line.StartsWith("Generated:")).ShouldBe(Text(first).Where(line => !line.StartsWith("Generated:")));
        again.FirmBlock.ShouldBe(first.FirmBlock);
        (again.Title, again.FooterTitle).ShouldBe((first.Title, first.FooterTitle));
        Text(again).ShouldContain("Generated: 2027-01-09 10:00 (UTC)");
    }

    // R18, R24: a confirmation says nothing of settlement, a break, a balance or a holding.
    [Test]
    public void AConfirmationOfABrokenFill_ReadsAsItsConfirmation()
    {
        var broken = Text(Confirmation(Broken()));

        broken.ShouldBe(Text(Confirmation()));
        broken.ShouldNotContain(line => line.Contains("cancel", StringComparison.OrdinalIgnoreCase)
                                        || line.Contains("balance", StringComparison.OrdinalIgnoreCase)
                                        || line.StartsWith("Settled", StringComparison.Ordinal));
    }

    // Reports §9.3: an amount has the decimal places of its currency.
    [Test]
    public void AnAmountInACurrencyWithNoDecimalPlaces_HasNone()
    {
        var yen = Buy() with { Principal = -150120m, Fee = -750m };

        var text = Text(Confirmation(Sources(yen, accountCurrency: "JPY", netCash: -150870m)));

        text.ShouldContain("Gross amount: 150,120 JPY");
        text.ShouldContain("Total paid from your account: 150,870 JPY");
    }
}
