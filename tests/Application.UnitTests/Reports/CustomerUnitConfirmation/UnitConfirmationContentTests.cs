using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.Reports.CustomerUnitConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerUnitConfirmation;

/// <summary>Fund-dealing R39 (docs/features/fund-dealing.md): the words of a Unit Confirmation, on the deals A1 and R1 of
/// §1.1.</summary>
public class UnitConfirmationContentTests
{
    private const string NotKnown = "The price of a pricing day is worked out after that day. It was not known when this instruction was entered.";

    private static readonly DateTimeOffset GeneratedAt = new(2027, 2, 17, 13, 10, 0, TimeSpan.Zero);

    private static UnitConfirmationSources Application() => new(
        "Demo Advisory",
        new FirmDetails("Demo Wealth Limited", "1 Example Street\nWellington 6011", "Questions: units@demo.example", null),
        "Morgan Tane",
        "Morgan custodial NZD",
        "NZD",
        2,
        "North Balanced Fund",
        "NBF",
        DealingInstructionKind.Application,
        9_245.5621m,
        1.0816m,
        10_000m,
        false,
        new DateOnly(2027, 2, 15),
        new DateTimeOffset(2027, 2, 15, 1, 30, 0, TimeSpan.Zero),
        Guid.Parse("7c1e5d20-93ab-4f6e-8d47-1b2c3d4e5f60"),
        new DateTimeOffset(2027, 2, 17, 13, 0, 0, TimeSpan.Zero),
        9_245.5621m,
        -10_000m);

    private static UnitConfirmationSources Redemption(bool allUnits = false) => Application() with
    {
        CustomerName = "Jordan Lee",
        AccountName = "Jordan custodial NZD",
        Kind = DealingInstructionKind.Redemption,
        Units = 12_345.6789m,
        Price = 1.0850m,
        Amount = 13_395.06m,
        AllUnits = allUnits,
        PricingDay = new DateOnly(2027, 2, 16),
        SecurityLegs = -12_345.6789m,
        CashLegs = 13_395.06m
    };

    private static List<(string Label, string Value)> Table(TradeConfirmationContent content) =>
        content.Blocks.OfType<TradeConfirmationLines>().ShouldHaveSingleItem().Lines.Select(line => (line.Label, line.Value)).ToList();

    private static List<string> Sentences(TradeConfirmationContent content) =>
        content.Blocks.OfType<TradeConfirmationText>().Select(block => block.Text).ToList();

    [Test]
    public void AnApplication_SaysWhatWasIssued_AtWhichPrice_AndWhatWasPaid()
    {
        var content = UnitConfirmationReport.Build(Application(), GeneratedAt);

        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street", "Wellington 6011", "Questions: units@demo.example"]);
        (content.Title, content.CustomerName, content.FooterTitle, content.CheckFailure)
            .ShouldBe(("Unit Confirmation", "Morgan Tane", "Unit Confirmation 7c1e5d20", null));
        content.Header.ShouldBe([
            "Customer: Morgan Tane", "Account: Morgan custodial NZD (NZD)", "Reference: 7c1e5d20", "Generated: 2027-02-17 13:10 (UTC)"]);
        content.Blocks[0].ShouldBeOfType<TradeConfirmationLines>();
        Table(content).ShouldBe([
            ("We issued to you", "9,245.5621 units of North Balanced Fund (NBF)"),
            ("Managed by", "Demo Wealth Limited"),
            ("Price per unit", "1.0816 NZD"),
            ("Pricing day", "2027-02-15"),
            ("Entered", "2027-02-15"),
            ("Dealt and booked to your account", "2027-02-17"),
            ("Paid from your account", "10,000.00 NZD"),
            ("Fees deducted", "None")
        ]);
        Sentences(content).ShouldBe([
            NotKnown, "Check this against your own records. If it is not what you expect, tell Demo Wealth Limited.", "Every date is a UTC date."]);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ARedemption_SaysWhatWasRedeemed_AndWhenTheMoneyCanBeWithdrawn(bool allUnits)
    {
        var content = UnitConfirmationReport.Build(Redemption(allUnits), GeneratedAt);

        var table = Table(content);
        table[0].ShouldBe(("We redeemed for you", "12,345.6789 units of North Balanced Fund (NBF)"));
        table[2].ShouldBe(("Price per unit", "1.085 NZD"));
        table[6].ShouldBe(("Paid into your account", "13,395.06 NZD"));
        string[] all = allUnits ? ["This redemption took all the units of this account."] : [];
        Sentences(content).ShouldBe([
            .. all, NotKnown, "The money can be withdrawn once the fund has paid it into our client money account.",
            "Check this against your own records. If it is not what you expect, tell Demo Wealth Limited.", "Every date is a UTC date."]);
        content.CheckFailure.ShouldBeNull();
    }

    /// <summary>A tenant that has set no name is printed by its own.</summary>
    [Test]
    public void WithoutFirmDetails_TheTenantIsTheFirm()
    {
        var content = UnitConfirmationReport.Build(Application() with { FirmDetails = FirmDetails.None }, GeneratedAt);

        content.FirmBlock.ShouldBe(["Demo Advisory"]);
        Table(content)[1].ShouldBe(("Managed by", "Demo Advisory"));
    }

    [Test]
    public void EntriesThatAreNotThoseOfTheInstruction_AreAFailure()
    {
        foreach (var sources in new[]
                 {
                     Application() with { SecurityLegs = 9_245.5620m }, Application() with { CashLegs = 10_000m },
                     Redemption() with { SecurityLegs = 12_345.6789m }, Redemption() with { CashLegs = 13_395.05m }
                 })
        {
            UnitConfirmationReport.Build(sources, GeneratedAt).CheckFailure
                .ShouldBe("The entries of this deal are not the units and the amount of its instruction.");
        }

        // A redemption worth less than half a cent pays nothing, and has no cash leg.
        UnitConfirmationReport.Build(Redemption() with { Amount = 0m, CashLegs = 0m }, GeneratedAt).CheckFailure.ShouldBeNull();
    }

    [Test]
    public void ThePdf_IsOnePage_WithEveryLine()
    {
        var content = UnitConfirmationReport.Build(Redemption(allUnits: true), GeneratedAt);

        using var document = PdfDocument.Open(TradeConfirmationPdf.Render(content));

        document.NumberOfPages.ShouldBe(1);
        var text = string.Join(' ', document.GetPage(1).GetWords().Select(word => word.Text));
        foreach (var line in content.FirmBlock.Concat(content.Header).Concat(Sentences(content))
                     .Concat(Table(content).SelectMany(line => new[] { line.Label, line.Value })))
        {
            text.ShouldContain(line);
        }

        text.ShouldContain("Jordan Lee Unit Confirmation 7c1e5d20 Page 1 of 1");
    }
}
