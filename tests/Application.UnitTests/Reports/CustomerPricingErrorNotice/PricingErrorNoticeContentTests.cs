using MyWealthV2.Application.Reports.CustomerPricingErrorNotice;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerPricingErrorNotice;

/// <summary>Fund-pricing-errors R38 (docs/features/fund-pricing-errors.md): the words of a Pricing Error Notice, on the lines of
/// §1.1.</summary>
public class PricingErrorNoticeContentTests
{
    private const string NoticeText =
        "On 8 and 9 June 2027 one holding of the fund was counted at too high a value, so the unit price of those two days was too high.";

    private static readonly DateTimeOffset GeneratedAt = new(2027, 6, 23, 13, 10, 0, TimeSpan.Zero);

    private static readonly PricingErrorNoticeDeal SamsApplication = new(
        new DateOnly(2027, 6, 8), 4, 1.1059m, 1.1005m, DealingInstructionKind.Application, null, null, 20_000m, 18_084.8177m, 20_000m,
        18_173.5574m, 20_000m, 97.66m);

    private static PricingErrorNoticeSources Sam() => new(
        "Demo Advisory",
        new FirmDetails("Demo Wealth Limited", "1 Example Street\nWellington 6011", "Questions: units@demo.example", null),
        "Sam Patel",
        "Sam custodial NZD",
        "NZD",
        2,
        "North Balanced Fund",
        "NBF",
        4,
        NoticeText,
        5m,
        [SamsApplication],
        97.66m,
        88.7397m,
        97.66m,
        false,
        CompensationRemedy.Units,
        new DateTimeOffset(2027, 6, 23, 13, 0, 58, TimeSpan.Zero));

    private static List<string> Headings(TradeConfirmationContent content) =>
        content.Blocks.OfType<TradeConfirmationHeading>().Select(block => block.Text).ToList();

    private static List<string> Sentences(TradeConfirmationContent content) =>
        content.Blocks.OfType<TradeConfirmationText>().Select(block => block.Text).ToList();

    private static TradeConfirmationTable Table(TradeConfirmationContent content) =>
        content.Blocks.OfType<TradeConfirmationTable>().ShouldHaveSingleItem();

    [Test]
    public void TheNotice_SaysWhatHappened_WhatItDid_AndWhatWasDone()
    {
        var content = PricingErrorNoticeReport.Build(Sam(), GeneratedAt);

        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street", "Wellington 6011", "Questions: units@demo.example"]);
        (content.Title, content.CustomerName, content.FooterTitle, content.CheckFailure)
            .ShouldBe(("Notice of a pricing error", "Sam Patel", "Notice of a pricing error", null));
        content.Header.ShouldBe([
            "Customer: Sam Patel", "Account: Sam custodial NZD (NZD)", "Fund: North Balanced Fund (NBF)", "Generated: 2027-06-23 13:10 (UTC)"]);
        Headings(content).ShouldBe(["What happened", "Your dealing at these prices", "What we have done"]);
        Table(content).Columns.ShouldBe([
            "Pricing day", "Instruction", "Price published", "Correct price", "As dealt", "At the correct price", "Difference"]);
        Table(content).Rows.ShouldHaveSingleItem().ShouldBe([
            "2027-06-08", "Application of 20,000.00 NZD", "1.1059", "1.1005", "18,084.8177 units", "18,173.5574 units", "97.66 NZD"]);
        Sentences(content).ShouldBe([
            NoticeText,
            "In all: 97.66 NZD.",
            "We issued 88.7397 units of North Balanced Fund to this account on 2027-06-23, at no cost to you. They are the units you are short of.",
            "The published price of a day is not changed. The correct price is shown here for your records.",
            "Check this against your own records. If it is not what you expect, tell Demo Wealth Limited.",
            "Every date is a UTC date."
        ]);
    }

    private static IEnumerable<TestCaseData> Remedies()
    {
        yield return new TestCaseData(
            Sam() with { Remedy = CompensationRemedy.Payment, Units = 13.3110m, Amount = 14.65m, Loss = 14.65m },
            "We paid 14.65 NZD into this account on 2027-06-23. It can be withdrawn once the fund has paid it into our client money account.")
            .SetArgDisplayNames("Payment");
        yield return new TestCaseData(
            Sam() with { Remedy = CompensationRemedy.OutsidePlatform, BookedAt = null },
            "We owe you 97.66 NZD. Nothing can be paid into this account, so Demo Wealth Limited will pay you directly.")
            .SetArgDisplayNames("OutsidePlatform");
        yield return new TestCaseData(
            Sam() with { BelowMinimum = true, Remedy = null, BookedAt = null, Loss = 2.39m, Amount = 2.39m },
            "The difference is below 5.00 NZD, the least amount this fund pays for a pricing error. Nothing was issued or paid.")
            .SetArgDisplayNames("Below the least compensation");
    }

    [TestCaseSource(nameof(Remedies))]
    public void EachRemedy_HasItsOwnSentence(PricingErrorNoticeSources sources, string sentence) =>
        Sentences(PricingErrorNoticeReport.Build(sources, GeneratedAt))[2].ShouldBe(sentence);

    /// <summary>What the price decided is printed: the money of a redemption, and both for one by amount. A gain is said in
    /// words.</summary>
    [Test]
    public void EachKindOfDeal_IsARow_AsDealtAndAtTheCorrectPrice()
    {
        var redemption = SamsApplication with
        {
            PricingDay = new DateOnly(2027, 6, 9), PublishedPrice = 1.1078m, CorrectPrice = 1.1025m, Kind = DealingInstructionKind.Redemption
        };
        var content = PricingErrorNoticeReport.Build(
            Sam() with
            {
                Deals =
                [
                    SamsApplication,
                    redemption with
                    {
                        Form = RedemptionForm.Units, RequestedUnits = 5_000m, RequestedAmount = null, Units = 5_000m, Amount = 5_539m,
                        CorrectUnits = 5_000m, CorrectAmount = 5_512.50m, Loss = -26.50m
                    },
                    redemption with
                    {
                        Form = RedemptionForm.All, RequestedAmount = null, Units = 40_000m, Amount = 44_312m, CorrectUnits = 40_000m,
                        CorrectAmount = 44_100m, Loss = -212m
                    },
                    redemption with
                    {
                        Form = RedemptionForm.Amount, RequestedAmount = 1_000m, Units = 902.6901m, Amount = 1_000m, CorrectUnits = 907.0295m,
                        CorrectAmount = 1_000m, Loss = -4.78m
                    }
                ]
            },
            GeneratedAt);

        Table(content).Rows.Skip(1).ShouldBe(
        [
            ["2027-06-09", "Redemption of 5,000.0000 units", "1.1078", "1.1025", "5,539.00 NZD", "5,512.50 NZD", "26.50 NZD in your favour"],
            ["2027-06-09", "Redemption of all units", "1.1078", "1.1025", "44,312.00 NZD", "44,100.00 NZD", "212.00 NZD in your favour"],
            ["2027-06-09", "Redemption of 1,000.00 NZD", "1.1078", "1.1025", "902.6901 units, 1,000.00 NZD", "907.0295 units, 1,000.00 NZD", "4.78 NZD in your favour"]
        ]);
    }

    /// <summary>Fund-tax R33: units that tax moved have no instruction, so the notice says what they were for.</summary>
    [Test]
    public void UnitsThatTaxMoved_AreRows_WithTheTaxInTheirWords()
    {
        var tax = SamsApplication with { Kind = null, RequestedAmount = null };
        var content = PricingErrorNoticeReport.Build(
            Sam() with
            {
                Deals =
                [
                    tax with { DealKind = PricingErrorDealKind.TaxCancellation, Units = 155.8912m, Amount = 172.40m, CorrectUnits = 156.6561m, CorrectAmount = 172.40m, Loss = -0.84m },
                    tax with { DealKind = PricingErrorDealKind.TaxIssue, Units = 37.9781m, Amount = 42m, CorrectUnits = 38.1644m, CorrectAmount = 42m, Loss = 0.21m }
                ]
            },
            GeneratedAt);

        Table(content).Rows.ShouldBe(
        [
            ["2027-06-08", "Units cancelled for tax of 172.40 NZD", "1.1059", "1.1005", "155.8912 units", "156.6561 units", "0.84 NZD in your favour"],
            ["2027-06-08", "Units issued for a tax credit of 42.00 NZD", "1.1059", "1.1005", "37.9781 units", "38.1644 units", "0.21 NZD"]
        ]);
    }

    /// <summary>A Tenant that has set no name is printed by its own, and a figure with more decimals than the fund has now keeps
    /// them.</summary>
    [Test]
    public void WithoutFirmDetails_TheTenantIsTheFirm_AndNoDecimalIsLost()
    {
        var content = PricingErrorNoticeReport.Build(Sam() with { FirmDetails = FirmDetails.None, UnitDecimals = 2 }, GeneratedAt);

        content.FirmBlock.ShouldBe(["Demo Advisory"]);
        Sentences(content).ShouldContain("Check this against your own records. If it is not what you expect, tell Demo Advisory.");
        Table(content).Rows[0][4].ShouldBe("18,084.8177 units");
    }

    [Test]
    public void ThePdf_IsOnePage_WithEveryLine()
    {
        var content = PricingErrorNoticeReport.Build(Sam(), GeneratedAt);

        using var document = PdfDocument.Open(TradeConfirmationPdf.Render(content));

        document.NumberOfPages.ShouldBe(1);
        var text = string.Join(' ', document.GetPage(1).GetWords().Select(word => word.Text));
        foreach (var line in content.FirmBlock.Concat(content.Header).Concat(Headings(content)).Concat(["18,084.8177 units", "18,173.5574 units"]))
        {
            text.ShouldContain(line);
        }

        text.ShouldContain("Sam Patel Notice of a pricing error Page 1 of 1");
    }
}
