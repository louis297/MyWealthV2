using MyWealthV2.Application.Reports.FundUpdate;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.UnitTests.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundUpdateFixtures;

namespace MyWealthV2.Application.UnitTests.Reports.FundUpdate;

/// <summary>Fund-update R29 and R33 to R39 (docs/features/fund-update.md): the words of a Fund Update, on §1.1.</summary>
public class FundUpdateReportTests
{
    private static readonly DateTimeOffset MadeAt = new(2028, 4, 3, 2, 40, 0, TimeSpan.Zero);

    private static FundUpdateSources Sources(FundUpdateInputs? inputs = null)
    {
        inputs ??= FundUpdateFixtures.Example();
        return new FundUpdateSources(["Demo Wealth Limited", "1 Example Street"], "North Balanced Fund", "NBF", "NZD", FundUpdateFigures.Of(inputs), inputs.Settings);
    }

    private static FundUpdateContent Build(FundUpdateInputs? inputs = null) => FundUpdateReport.Build(Sources(inputs), MadeAt);

    private static List<string> Texts(FundUpdateContent content, int section) =>
        [.. content.Sections[section].Blocks.OfType<FundUpdateText>().Select(block => block.Text)];

    private static List<FundUpdateTable> Tables(FundUpdateContent content, int section) => [.. content.Sections[section].Blocks.OfType<FundUpdateTable>()];

    private static string[] Rows(FundUpdateTable table) => [.. table.Rows.Select(row => string.Join(" | ", row))];

    /// <summary>A fund that is priced since the first of July, is no PIE and lost 5%.</summary>
    private static FundUpdateInputs Young() => FundUpdateFixtures.Example() with
    {
        QuarterEnd = new DateOnly(2027, 12, 31), StartDate = new DateOnly(2027, 7, 1), Settings = null, TargetMix = null,
        Returns = new FundReturnInputs(Series((new DateOnly(2027, 7, 1), 1m), (new DateOnly(2027, 12, 31), 0.95m))),
        Valuations = [.. Enumerable.Range(0, 184).Select(day => new FundValueOfDay(new DateOnly(2027, 7, 1).AddDays(day), 100_000m, true))],
        Charges = [new FundChargeOfDay(new DateOnly(2027, 12, 31), FundChargeKind.ManagementFee, 504.10958904m, true)]
    };

    [Test]
    public void TheHeader_AndTheTenSections_AreInTheirOrder()
    {
        var content = Build();

        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street"]);
        content.Header.ShouldBe(
        [
            "North Balanced Fund (NBF)", "Scheme: Demo Wealth Investment Funds", "For the quarter ended 31 March 2028", "Made on 3 April 2028 (UTC)"
        ]);
        content.Sections.Select(section => section.Title).ShouldBe(
        [
            "What is the purpose of this update?", "Description of this fund", "What are the risks of investing?", "How has the fund performed?",
            "What fees are investors charged?", "Example of how this applies to an investor", "What does the fund invest in?", "Key personnel",
            "Further information", "Notes"
        ]);
        content.FooterTitle.ShouldBe("Fund Update, North Balanced Fund, 31 March 2028");
    }

    /// <summary>R35: the sentence that names the Act is the firm's own, and is printed only when the firm states it.</summary>
    [Test]
    public void TheStatementOfTheAct_IsPrintedOnlyForAFirmThatMakesIt()
    {
        const string before = "This document tells you how North Balanced Fund has performed and what fees were charged. The document will help you to compare the fund with other funds.";
        const string after = "This information is not audited and may be updated.";

        Texts(Build(), 0).ShouldBe([$"{before} {after}"]);
        Texts(Build(FundUpdateFixtures.Example() with { Settings = Settings(new FundUpdateTerms(PreparedUnderActStated: true)) }), 0)
            .ShouldBe([$"{before} Demo Wealth Limited prepared this update in accordance with the Financial Markets Conduct Act 2013. {after}"]);
    }

    [Test]
    public void TheDescription_HasTheValueAndTheStart()
    {
        var content = Build();

        Texts(content, 1).ShouldBe(["The North Balanced Fund invests in a mix of shares, listed property and cash."]);
        Rows(Tables(content, 1).Single()).ShouldBe(["Total value of the fund | 838,687 NZD", "The date the fund started | 1 February 2027"]);
    }

    /// <summary>R36: the category that is worked out, and the time its returns cover.</summary>
    [Test]
    public void TheRisks_HaveTheScaleAndTheSentences()
    {
        var content = Build();

        content.Sections[2].Blocks[0].ShouldBe(new FundUpdateSubheading("Risk indicator for North Balanced Fund"));
        FilledBox(content).ShouldBe("4");
        Texts(content, 2).ShouldBe(
        [
            "The risk indicator is rated from 1 (low) to 7 (high). The rating reflects how much the value of the fund's assets goes up and down. A higher risk generally means higher potential returns over time, but more ups and downs along the way.",
            "To help you clarify your own attitude to risk, you can seek financial advice or work out your risk profile at https://demowealth.example.test/risk-profile.",
            "Note that even the lowest category does not mean a risk-free investment, and there are other risks that are not captured by this rating.",
            "This risk indicator is not a guarantee of a fund's future performance. The risk indicator is based on the returns data for the 60 weeks to 31 March 2028. While risk indicators are usually relatively stable, they do shift from time to time. The risk indicator will continue to be updated in future fund updates.",
            "See the product disclosure statement (PDS) for more information about the risks associated with investing in this fund."
        ]);
    }

    [Test]
    public void AStatedCategory_IsPrintedInThePlaceOfTheOneWorkedOut()
    {
        var content = Build(FundUpdateFixtures.Example() with { Settings = Settings(new FundUpdateTerms(StatedRiskCategory: new StatedRiskTerms(5, "An index fills the missing years."))) });

        FilledBox(content).ShouldBe("5");
        Texts(content, 2)[1].ShouldEndWith("work out your risk profile at Not stated.");
        Texts(content, 2)[3].ShouldStartWith("This risk indicator is not a guarantee of a fund's future performance. While risk indicators");
        Texts(content, 9).ShouldContain("Demo Wealth Limited worked out the risk indicator itself: An index fills the missing years.");
        Texts(content, 9).ShouldNotContain(text => text.StartsWith("The risk indicator is based on"));
    }

    /// <summary>Fund-limits R5: a category that the fund does not aim at is no row of the document, and no range is printed.</summary>
    [Test]
    public void TheTargetMix_HasNoRange_AndNoRowOfZero()
    {
        var target = FundTargetInvestmentMix.First(
            DealingFixtures.Fund(), [new(AssetCategory.CashAndCashEquivalents, 100, 98, 100), new(AssetCategory.Other, 0, 0, 2)], 41, MadeAt);

        Rows(Tables(Build(FundUpdateFixtures.Example() with { TargetMix = target }), 6)[1]).ShouldBe(["Cash and cash equivalents | 100.00%"]);
    }

    /// <summary>R37: the two returns of the past year, and a graph of one year and the time since the start.</summary>
    [Test]
    public void ThePerformance_IsATableAndAGraph()
    {
        var content = Build();

        var table = Tables(content, 3).Single();
        table.Columns.ShouldBe(["", "Past year"]);
        Rows(table).ShouldBe(
        [
            "Annual return (after deductions for charges and tax) | 3.18%", "Annual return (after deductions for charges but before tax) | 3.30%",
            "Market index annual return (reflects no deduction for charges and tax) | Not available"
        ]);
        var graph = content.Sections[3].Blocks.OfType<FundUpdateDrawing>().Single().Svg;
        SvgTexts(graph, "slot-label").ShouldBe(["2028", "Average annual return"]);
        SvgTexts(graph, "bar-value").ShouldBe(["+3.18%", "+4.06%"]);
        Texts(content, 3).ShouldBe(
        [
            "No market index is shown. See the notes.",
            "This shows the return after fund charges and tax for each year ending 31 March since the fund started. The last bar shows the average annual return since the fund started, up to 31 March 2028.",
            "Important: This does not tell you how the fund will perform in the future.",
            "Returns in this update are after tax at the highest prescribed investor rate (PIR) of tax for an individual New Zealand resident. Your tax may be lower."
        ]);
    }

    /// <summary>R37: five years have their column, and the bars of a fund with no tax settings are before tax.</summary>
    [TestCase("2023-03-31", "Average", "since the fund started, up to 31 March 2028.", 5)]
    [TestCase("2018-03-31", "Average", "for the last 10 years, up to 31 March 2028.", 10)]
    [TestCase("2025-03-31", "Average annual return", "since the fund started, up to 31 March 2028.", 3)]
    public void AnOlderFund_HasItsYears(string firstPriceDay, string lastLabel, string ending, int bars)
    {
        var first = DateOnly.Parse(firstPriceDay);
        var prices = Series([.. Enumerable.Range(0, 11).Select(year => (Day: first.AddYears(year), Price: 1m + (0.05m * year))).Where(price => price.Day <= QuarterEnd)]);

        var content = Build(FundUpdateFixtures.Example() with { StartDate = first, Returns = new FundReturnInputs(prices) });

        var table = Tables(content, 3).Single();
        table.Columns.ShouldBe(bars >= 5 ? ["", "Average over past 5 years", "Past year"] : ["", "Past year"]);
        table.Rows[0].Skip(1).ShouldAllBe(cell => cell == "Not worked out");
        var graph = content.Sections[3].Blocks.OfType<FundUpdateDrawing>().Single().Svg;
        SvgTexts(graph, "slot-label").Count.ShouldBe(bars + 1);
        SvgTexts(graph, "slot-label")[^1].ShouldBe(lastLabel);
        Texts(content, 3)[1].ShouldStartWith("This shows the return after fund charges and before tax for each");
        Texts(content, 3)[1].ShouldEndWith(ending);
        Texts(content, 3).ShouldNotContain(text => text.Contains("(PIR)"));
        Texts(content, 9).ShouldContain("Demo Wealth Limited has not stated that North Balanced Fund is a portfolio investment entity. No return after tax is worked out.");
    }

    [Test]
    public void TheFees_AreAPercentageOfTheAverageValue()
    {
        var content = Build();

        Texts(content, 4)[0].ShouldBe("Investors in North Balanced Fund are charged fund charges. In the year to 31 March 2028 these were:");
        Rows(Tables(content, 4).Single()).ShouldBe(
        [
            "Total fund charges | 1.75%", "Which are made up of: | ", "Total management and administration charges | 1.75%", "Including: | ",
            "Manager's basic fee | 1.00%", "Other management and administration charges | 0.75%", "Total performance-based fees | 0.00%", "Other charges | None"
        ]);
    }

    [Test]
    public void TheExample_IsOfThePastYear() =>
        Texts(Build(), 5)[1].ShouldBe(
            "An investor had 10,000.00 NZD in the fund at the start of the year and did not make any further contributions. At the end of the year, the investor received a return after fund charges were deducted of 330.05 NZD (that is 3.30% of the initial 10,000.00 NZD). The investor also paid 0.00 NZD in other charges. This gives the investor a total return after tax of 317.90 NZD for the year.");

    /// <summary>R36 to R38: what a fund that is younger than a year, that lost, and that states nothing has.</summary>
    [Test]
    public void AYoungFundThatLost_SaysSo()
    {
        var content = Build(Young());

        content.Header[1].ShouldBe("Scheme: Not stated");
        Texts(content, 1).ShouldBe(["Not stated"]);
        FilledBox(content).ShouldBeNull();
        Texts(content, 2)[0].ShouldBe("Not available");
        Tables(content, 3).Single().Rows.Select(row => row[1]).ShouldBe(["Not applicable", "Not applicable", "Not available"]);
        Texts(content, 3).ShouldBe(
            ["No market index is shown. See the notes.", "North Balanced Fund has not existed for a whole year to 31 March. No annual return graph is shown."]);
        content.Sections[3].Blocks.OfType<FundUpdateDrawing>().ShouldBeEmpty();
        Texts(content, 4)[0].ShouldBe("Investors in North Balanced Fund are charged fund charges. From 1 July 2027 to 31 December 2027 these were, as a rate for a year:");
        Tables(content, 4).Single().Rows[0][1].ShouldBe("1.00%");
        Texts(content, 5)[1].ShouldBe(
            "An investor had 10,000.00 NZD in the fund on 1 July 2027 and did not make any further contributions. On 31 December 2027, the investor incurred a loss after fund charges were deducted of 500.00 NZD (that is 5.00% of the initial 10,000.00 NZD). The investor also paid 0.00 NZD in other charges. No return after tax is worked out. See the notes.");
        Texts(content, 6).ShouldContain("Not stated");
        Texts(content, 7).ShouldBe(["Not stated"]);
        Texts(content, 8).ShouldBe(
            ["You can also obtain this information, the PDS for Not stated, and some additional information from the offer register at Not stated."]);
        Texts(content, 9).ShouldContain("The fund has not existed for a whole year to 31 March. The fund charges are an estimate: the charges from 1 July 2027 to 31 December 2027, as a rate for a year.");
        Texts(content, 9).ShouldContain("North Balanced Fund has less than one year of weekly returns. No risk indicator is worked out.");
    }

    /// <summary>R38: a loss after tax is a total loss.</summary>
    [Test]
    public void ALossAfterTax_IsATotalLoss()
    {
        var prices = Series((OpeningDay, 1m), (AppliedDay, 0.99m), (QuarterEnd, 0.98m));

        Texts(Build(FundUpdateFixtures.Example() with { Returns = new FundReturnInputs(prices, TaxHistory()) }), 5)[1]
            .ShouldContain("This gives the investor a total loss after tax of ");
    }

    [Test]
    public void TheInvestments_AreAPieAndThreeTables()
    {
        var content = Build();

        var pie = content.Sections[6].Blocks.OfType<FundUpdateDrawing>().Single().Svg;
        SvgTexts(pie, "slice-label").ShouldBe(
        [
            "Cash and cash equivalents 13.86%", "International fixed interest 3.16%", "Australasian equities 47.14%", "International equities 23.71%",
            "Listed property 10.00%", "Other 0.16%", "Unknown 1.98%"
        ], ignoreOrder: true);
        var tables = Tables(content, 6);
        Rows(tables[0]).ShouldBe(
        [
            "Cash and cash equivalents | 13.86%", "International fixed interest | 3.16%", "Australasian equities | 47.14%", "International equities | 23.71%",
            "Listed property | 10.00%", "Other | 0.16%", "Unknown | 1.98%"
        ]);
        Rows(tables[1]).ShouldBe(
        [
            "Cash and cash equivalents | 10.00%", "International fixed interest | 5.00%", "Australasian equities | 45.00%", "International equities | 30.00%",
            "Listed property | 10.00%"
        ]);
        tables[2].Columns.ShouldBe(["Name", "Type", "Country", "Percentage of net asset value"]);
        Rows(tables[2]).ShouldBe(
        [
            "Koru Holdings | Australasian equities | NZ | 47.22%", "Acme Corporation | International equities | US | 19.00%",
            "Cash (NZD) | Cash and cash equivalents | - | 13.09%", "Haven Property | Listed property | NZ | 10.02%",
            "World Fund | Interest in a diversified fund | US | 7.92%", "Newco | Unknown | Not stated | 1.98%",
            "Cash (USD) | Cash and cash equivalents | - | 0.79%"
        ]);
        Texts(content, 6)[^1].ShouldBe("The top 7 investments make up 100.01% of the net asset value of the fund.");
        var hedged = FundUpdateFixtures.Example() with { Settings = Settings(new FundUpdateTerms(CurrencyHedging: "Half of the US dollars are hedged.")) };
        Texts(Build(hedged), 6)[^1].ShouldBe("Half of the US dollars are hedged.");
    }

    /// <summary>R6, R38: a person who starts after the quarter end is left out.</summary>
    [Test]
    public void TheKeyPersonnel_HaveTheirTime()
    {
        var settings = Settings(new FundUpdateTerms(KeyPersonnel:
        [
            new("Rua Example", "Chief investment officer", new DateOnly(2026, 10, 1), new("Portfolio manager", "Sample Asset Management Limited", 52, false)),
            new("Kit Example", "Senior investment analyst", new DateOnly(2027, 2, 1), new("Director", "Sample Trust", 13, true)),
            new("Ari Example", "Analyst", new DateOnly(2027, 2, 1)), new("Sam Example", "Analyst", QuarterEnd.AddDays(1))
        ]));

        var table = Tables(Build(FundUpdateFixtures.Example() with { Settings = settings }), 7).Single();

        table.Columns.ShouldBe(["Name", "Current position", "Time in current position", "Previous or other position"]);
        Rows(table).ShouldBe(
        [
            "Rua Example | Chief investment officer | 1 year and 6 months | Portfolio manager, Sample Asset Management Limited, 4 years and 4 months",
            "Kit Example | Senior investment analyst | 1 year and 2 months | Director, Sample Trust, 1 year and 1 month (current)",
            "Ari Example | Analyst | 1 year and 2 months | -"
        ]);
    }

    [Test]
    public void TheNotes_AreTheSentencesOfTheFigures_AndThenTheFirmsOwn()
    {
        var example = FundUpdateFixtures.Example();
        var inputs = example with
        {
            Settings = Settings(new FundUpdateTerms(SchemeName: "Demo Wealth Investment Funds", OfferRegisterUrl: "https://a.example.test/NBF", Notes: "A note of the firm.")),
            Returns = example.Returns with
            {
                Tax = example.Returns.Tax! with { MultiRatePieTo = new DateOnly(2028, 3, 30) },
                PricingErrors = [new DecidedPricingError(OpeningDay, 1.0150m, 1.0050m, 1.00m, PricingErrorStatus.Applied)]
            }
        };

        var content = Build(inputs);

        Texts(content, 8).ShouldBe(
            ["You can also obtain this information, the PDS for Demo Wealth Investment Funds, and some additional information from the offer register at https://a.example.test/NBF."]);
        Texts(content, 9).ShouldBe(
        [
            "Returns are worked out from the unit prices that North Balanced Fund published. When a period starts or ends on a day with no price, the last price before that day is used.",
            "No market index return is shown. The system that made this document holds no market index for North Balanced Fund.",
            "Demo Wealth Limited states that North Balanced Fund is a multi-rate portfolio investment entity (PIE) from 29 December 2027. Returns after tax count no tax before that day.",
            "Demo Wealth Limited states that North Balanced Fund is not a portfolio investment entity after 30 March 2028. Returns after tax count no tax after that day.",
            "The unit price of 31 March 2027 was 1.0150. Demo Wealth Limited recorded a pricing error for that day: the correct price was 1.0050. Returns in this document use the published price.",
            "The fund charges are the management fee and the expenses that North Balanced Fund recorded. The charges inside a fund that North Balanced Fund invests in are not included.",
            "The risk indicator is based on the returns of North Balanced Fund for the 60 weeks to 31 March 2028. The fund has fewer than five years of returns, and no market index return was used for the rest. The indicator may be a less reliable guide to how much the value of the fund may go up and down.",
            "\"Unknown\" is an asset that Demo Wealth Limited has not put into a category: Newco.",
            "\"Other\" is: money that the fund is owed and has not been paid.",
            "The country of an investment is where its issuer is resident for tax, as Demo Wealth Limited recorded it.",
            "A note of the firm."
        ]);
    }

    /// <summary>R34: every section is in the file, the document is short, and neither a heading nor the words that a table or a graph needs
    /// stand on another page than what they are about.</summary>
    [Test]
    public void ThePdf_HasEveryWord()
    {
        foreach (var inputs in new[] { FundUpdateFixtures.Example(), Young() })
        {
            var content = Build(inputs);
            using var document = PdfDocument.Open(FundUpdatePdf.Render(content));
            var pages = document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))).ToList();
            var text = string.Join(' ', pages);

            pages.Count.ShouldBeInRange(2, 5);
            foreach (var words in content.Header.Concat(content.FirmBlock).Concat(content.Sections.Select(section => section.Title))
                         .Concat(content.Sections.SelectMany(section => section.Blocks).OfType<FundUpdateTable>().SelectMany(table => table.Rows).Select(row => row[0])))
            {
                text.ShouldContain(words);
            }

            foreach (var (words, beside) in new[]
                     {
                         ("Annual return graph", "Important: This does not tell you"), ("are charged fund charges.", "Total fund charges"),
                         ("Top 10 investments", "Cash (USD)"), ("Actual investment mix", "Australasian equities 47.14%")
                     })
            {
                pages.Where(page => page.Contains(words)).ShouldAllBe(page => page.Contains(beside));
            }

            foreach (var page in pages)
            {
                var body = page[..page.IndexOf(content.FooterTitle, StringComparison.Ordinal)].TrimEnd();
                content.Sections.ShouldAllBe(section => !body.EndsWith(section.Title));
            }
        }
    }

    private static string? FilledBox(FundUpdateContent content)
    {
        var svg = System.Xml.Linq.XDocument.Parse(content.Sections[2].Blocks.OfType<FundUpdateDrawing>().Single().Svg).Root!;
        return svg.Descendants().Where(element => (string?)element.Attribute("class") == "risk-number" && (string?)element.Attribute("fill") == "#FFFFFF")
            .Select(element => element.Value).SingleOrDefault();
    }

    private static List<string> SvgTexts(string svg, string cls) =>
        [.. System.Xml.Linq.XDocument.Parse(svg).Descendants().Where(element => (string?)element.Attribute("class") == cls).Select(element => element.Value)];
}
