using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.Reports.FundExitNotice;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Application.UnitTests.Reports.FundExitNotice;

/// <summary>Fund-tax-statements R24 (docs/features/fund-tax-statements.md): the words of a Fund Exit Notice, on E of §1.1.</summary>
public class FundExitNoticeContentTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2028, 1, 5, 13, 10, 0, TimeSpan.Zero);

    private static FundExitNoticeSources Eli(FundTaxQuarter? quarter = null) => new(
        "Demo Advisory", new FirmDetails("Demo Wealth Limited", "1 Example Street\nWellington 6011", "Questions: tax@demo.example", null), "Eli Example",
        null, true, "E NZD", "North Balanced Fund", "NBF", IrdNumber.TryParse("49091850"), "J8N3R5TWD-2028", "NZD",
        (quarter ?? Applied()).Lines.Single(line => line.AccountId == E));

    private static List<string> Sentences(TradeConfirmationContent content) => content.Blocks.OfType<TradeConfirmationText>().Select(block => block.Text).ToList();

    private static List<(string, string)> Lines(TradeConfirmationContent content) =>
        content.Blocks.OfType<TradeConfirmationLines>().ShouldHaveSingleItem().Lines.Select(line => (line.Label, line.Value)).ToList();

    [Test]
    public void AUnitHolderWhoHeldNothing_IsToldWhatIsTheirsToReturn()
    {
        var content = FundExitNoticeReport.Build(Eli(), GeneratedAt);

        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street", "Wellington 6011", "Questions: tax@demo.example"]);
        (content.Title, content.CustomerName, content.FooterTitle, content.CheckFailure).ShouldBe(("Fund Exit Notice", "Eli Example", "Fund Exit Notice", null));
        content.Header.ShouldBe(
        [
            "Customer: Eli Example", "IRD number: held by Demo Wealth Limited, not shown here", "Account: E NZD", "Fund: North Balanced Fund (NBF)",
            "IRD number of the fund: 049091850", "Reference: J8N3R5TWD-2028", "Generated: 2028-01-05 13:10 (UTC)"
        ]);
        content.Blocks.OfType<TradeConfirmationHeading>().Select(heading => heading.Text)
            .ShouldBe(["What happened", "The quarter from 2027-12-29 to 2027-12-31"]);
        Lines(content).ShouldBe(
        [
            ("Taxable income", "840.00 NZD"), ("Rate on file for the quarter", "28 %, no rate on file"), ("Rate applied", "0 %"),
            ("Tax paid by the fund on this income", "0.00 NZD"), ("Foreign tax credits", "0.00 NZD"), ("Imputation credits", "70.00 NZD"),
            ("Other tax credits", "0.00 NZD"), ("RWT credits", "0.00 NZD"), ("Paid to Inland Revenue as tax when you left", "0.00 NZD")
        ]);
        Sentences(content).ShouldBe(
        [
            "When North Balanced Fund applied the tax of the quarter from 2027-12-29 to 2027-12-31, on 2028-01-03, this account held no units of the fund. The fund treated you as having left and paid no tax on the income of that quarter.",
            "This income was attributed to you and no tax was paid on it. It is yours to include in your tax return, with the credits shown.",
            "The Fund Tax Statement of tax year 2028 will show this quarter with the rest of the year.",
            "This notice is not tax advice and not a form of Inland Revenue.",
            "Check this against your own records. If it is not what you expect, tell Demo Wealth Limited.",
            "Every date is a UTC date."
        ]);
    }

    [Test]
    public void AResidual_IsToldAsWhatWasPaid()
    {
        var residual = Applied(Quarter, [new(E, 5, Rate(28m, InvestorRateBasis.NotNotified), 840m, 0m, 0m, 0m)], new Dictionary<int, decimal> { [E] = 10m });

        var content = FundExitNoticeReport.Build(Eli(residual) with { IrdNumber = IrdNumber.TryParse("49098576"), FundIrdNumber = null }, GeneratedAt);

        content.Header[1].ShouldBe("IRD number: 049098576");
        content.Header[4].ShouldBe("IRD number of the fund: not set");
        Sentences(content)[0].ShouldBe(
            "When North Balanced Fund applied the tax of the quarter from 2027-12-29 to 2027-12-31, on 2028-01-03, the 10 units of this account were worth 10.42 NZD, which is not more than the tax of 235.20 NZD that the fund would have paid for you. The fund treated you as having left. It cancelled the units and pays their value to Inland Revenue as tax for you.");
        Sentences(content)[2].ShouldBe("You may claim the amount paid to Inland Revenue as a credit.");
        Lines(content)[^1].ShouldBe(("Paid to Inland Revenue as tax when you left", "10.42 NZD"));
    }

    [Test]
    public void ALoss_IsShownAsOne() =>
        Lines(FundExitNoticeReport.Build(
            Eli(Applied(Quarter, [new(E, 5, Rate(28m), -800m, 0m, 0m, 0m)], new Dictionary<int, decimal>())), GeneratedAt))[0]
            .ShouldBe(("Tax loss", "800.00 NZD"));

    [Test]
    public void ThePdf_IsOnePage()
    {
        using var document = PdfDocument.Open(TradeConfirmationPdf.Render(FundExitNoticeReport.Build(Eli(), GeneratedAt)));

        document.NumberOfPages.ShouldBe(1);
        string.Concat(document.GetPage(1).Letters.Select(letter => letter.Value)).Replace(" ", "", StringComparison.Ordinal).ShouldContain("840.00NZD");
    }
}
