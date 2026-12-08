using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.CustomerStatement.StatementFixture;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerStatement;

/// <summary>Customer-statement R14–R17, R31: the header, the firm block, section 1, the statements of section 2 and the
/// holdings of section 3, with the worked example of §1.1.</summary>
public class CustomerStatementSummaryTests
{
    private static CustomerPerformanceRead Incomplete(ReturnStatus status)
    {
        var read = PerformanceReportFixture.Example;
        return read with { Return = read.Return! with { TimeWeighted = read.Return.TimeWeighted with { Status = status } } };
    }

    [Test]
    public void TheFirmBlock_IsTheNameTheAddressLinesTheContactAndTheNote()
    {
        Build().FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street", "Wellington 6011", "Questions: statements@demo.example"]);
        Build(sources: Sources(firm: new FirmDetails(null, null, "Ask us", "FSP123"))).FirmBlock
            .ShouldBe(["North Advisory", "Ask us", "FSP123"]);
        Build(sources: Sources(firm: FirmDetails.None)).FirmBlock.ShouldBe(["North Advisory"]);
    }

    [Test]
    public void TheHeader_SaysWhoWhenAndInWhichCurrency()
    {
        var content = Build();

        content.Title.ShouldBe("Customer Statement");
        content.Header.ShouldBe(
        [
            "Customer: Ned North",
            "Period: 2026-06-15 to 2026-07-05",
            "Generated: 2026-07-08 01:15 UTC. Figures read at: 2026-07-08 01:15 UTC",
            "All amounts are in NZD, the reporting currency of Demo Wealth Limited, unless a currency code is written beside them. A day is a UTC date.",
            "Status: Complete"
        ]);
        (content.Status, content.CustomerName, content.FooterTitle, content.FooterStatus)
            .ShouldBe((StatementStatus.Complete, "Ned North", "Customer Statement, 2026-06-15 to 2026-07-05", (string?)null));
        content.CheckFailure.ShouldBeNull();
    }

    [Test]
    public void TheSections_AreTheSevenOfR15ToR21_InTheirOrder() =>
        Build().Sections.Select(section => section.Title).ShouldBe(
        [
            "1. Summary", "2. About this statement", "3. What we hold for you at the end of 2026-07-05", "4. Cash entries",
            "5. Security entries", "6. Income and tax", "7. Fees"
        ]);

    [Test]
    public void SectionOne_IsSixLinesThatAddUp_AndWhatIsUnderThem()
    {
        var section = Section(Build(), 1);

        Tables(section).Single().Rows.ShouldBe(
        [
            ["Value at the start", "0.00"],
            ["Paid in", "63,460.00"],
            ["Paid out", "-5,000.00"],
            ["Investment result before advisory fees", "1,526.69"],
            ["Advisory fees", "-25.11"],
            ["Value at the end (2026-07-05)", "59,961.58"]
        ]);
        Texts(section).ShouldBe(
        [
            "Nothing was held for you before 2026-06-15.",
            "The value at the end, by currency:",
            "NZD: 38,852.25",
            "USD: 12,145.76 USD at 1.738 (row of 2026-07-03): 21,109.33",
            "Return of the period, time-weighted, after advisory fees: 2.4703 %.",
            "Approximate: 2 day(s) could not be used.",
            "The Performance Report has the returns in detail."
        ]);
    }

    [Test]
    public void APeriodWithAnOpeningDay_NamesIt_AndSaysNothingAboutTheFirstDay()
    {
        var read = PerformanceReportFixture.Read(Jun(22), Jul(5));

        var section = Section(Build(read, period: new CustomerStatementBinding(CustomerId, Jun(22), Jul(5), "{}")), 1);

        Tables(section).Single().Rows[0][0].ShouldBe("Value at the start (2026-06-21)");
        Texts(section).ShouldNotContain("Nothing was held for you before 2026-06-22.");
    }

    [TestCase(ReturnStatus.OpeningIncomplete,
        "The value at the start is incomplete: on 2026-06-14 a holding had no price, or a currency had no exchange rate.")]
    [TestCase(ReturnStatus.ClosingIncomplete,
        "The value at the end is incomplete: on 2026-07-05 a holding had no price, or a currency had no exchange rate. Section 3 shows what could not be valued.")]
    [TestCase(ReturnStatus.FlowNotValued,
        "A payment in or out could not be converted to NZD, so not every amount of this table is available.")]
    public void AnIncompleteStatement_SaysSoInTheHeaderTheFooterAndSectionOne(ReturnStatus status, string sentence)
    {
        var content = Build(Incomplete(status));

        content.Status.ShouldBe(StatementStatus.Incomplete);
        content.Header[^1].ShouldBe("Status: Incomplete. See section 1.");
        content.FooterStatus.ShouldBe("Incomplete");
        Texts(Section(content, 1)).ShouldContain(sentence);
    }

    [TestCase(ReturnStatus.NoCapital)]
    [TestCase(ReturnStatus.NoSolution)]
    public void AReturnWithNoFigure_LeavesTheStatementComplete(ReturnStatus status)
    {
        var read = PerformanceReportFixture.Example;
        var noFigure = read with
        {
            Return = read.Return! with
            {
                TimeWeighted = read.Return.TimeWeighted with { Status = status, Net = new ReturnFigure(null, null) }
            }
        };

        var content = Build(noFigure);

        content.Status.ShouldBe(StatementStatus.Complete);
        Texts(Section(content, 1)).ShouldContain("Return of the period: not available.");
    }

    [Test]
    public void SectionTwo_PrintsTheStatementsOfR16_ThatApply()
    {
        Texts(Section(Build(), 2)).ShouldBe(
        [
            "This statement shows what Demo Wealth Limited held for you on the platform at the end of 2026-07-05, and every entry in your accounts from 2026-06-15 to 2026-07-05. It is not advice and it is not a tax statement.",
            "Check it against your own records. If a holding or an entry is not what you expect, tell Demo Wealth Limited. Questions: statements@demo.example",
            "This statement covers the accounts held on the platform. Not in this statement:",
            "Old broker: held elsewhere. Your adviser records it from outside statements. The platform has not checked its figures.",
            "A day is a UTC date. An entry is listed on the day it was booked. The values are those of the end of each day.",
            "A holding is valued at the latest price on or before the day. Section 3 shows the price and its date. A value in another currency is converted to NZD at the exchange rate of its own day.",
            "Not in any value: interest earned and not yet paid, a dividend announced and not yet paid, an advisory fee earned by your adviser and not yet collected, and an advisory fee that is owed and unpaid.",
            "Investment result before advisory fees is what your holdings and your cash earned or lost: changes of prices and of exchange rates, and income, less brokerage and tax kept by other countries.",
            "Money moved between your own accounts on the platform is listed in each account in section 4. It is neither paid in nor paid out in section 1.",
            "The stored values of the days in this statement do not change. A statement made later for the same period can differ only when the reporting currency of the firm was changed, or when an exchange rate was added for a day the firm has not closed.",
            "You may ask Demo Wealth Limited for a copy of its latest assurance report: the report of an independent auditor on how Demo Wealth Limited holds and records the money and investments of its clients."
        ]);
    }

    [Test]
    public void SectionTwo_LeavesOutTheStatementsThatDoNotApply()
    {
        var read = PerformanceReportFixture.NzdRead(Jun(15), [1_000.00m], [PerformanceReportFixture.Deposit(Jun(15), 1_000.00m)]);
        var everyday = Everyday(new StatementValuation(Jun(15), 1_000.00m, 0m, 1_000.00m, [])) with { ClosingDay = Jun(15) };

        var texts = Texts(Section(Build(read, Sources(accounts: [everyday], transactions: [], external: [], firm: new FirmDetails("Demo", null, null, null)),
            new CustomerStatementBinding(CustomerId, Jun(15), Jun(15), "{}")), 2));

        texts[1].ShouldBe("Check it against your own records. If a holding or an entry is not what you expect, tell Demo.");
        texts.ShouldNotContain(text => text.StartsWith("This statement covers", StringComparison.Ordinal));
        texts.ShouldContain("A holding is valued at the latest price on or before the day. Section 3 shows the price and its date.");
        texts.ShouldNotContain(text => text.StartsWith("Tax withheld for you", StringComparison.Ordinal));
        texts.ShouldNotContain(text => text.StartsWith("Money moved between your own accounts", StringComparison.Ordinal));
    }

    [Test]
    public void SectionThree_IsABlockPerAccount_FromTheStoredValuationOfTheLastDay()
    {
        var section = Section(Build(), 3);

        section.Blocks.OfType<StatementText>().Where(text => text.Heading).Select(text => text.Text).ShouldBe(["Everyday (NZD)", "US shares (USD)"]);
        var tables = Tables(section);
        tables[0].Columns.ShouldBe(["Line", "Quantity", "Price", "Market value", "Value", "Cost", "Unrealised gain"]);
        tables[0].Rows.ShouldBe(
        [
            ["Cash", "", "", "", "17,952.25", "", ""],
            ["AAA Alpha Limited", "10,000", "2.09 NZD (2026-07-03)", "20,900.00 NZD", "20,900.00", "20,030.00 NZD", "870.00 NZD"],
            ["Holdings", "", "", "", "20,900.00", "", ""],
            ["Total", "", "", "", "38,852.25", "", ""]
        ]);
        tables[1].Rows.ShouldBe(
        [
            ["Cash", "", "", "", "4,345.76 USD", "", ""],
            ["BBB Beta Inc", "50", "156 USD (2026-07-03)", "7,800.00 USD", "7,800.00 USD", "7,510.00 USD", "290.00 USD"],
            ["Holdings", "", "", "", "7,800.00 USD", "", ""],
            ["Total", "", "", "", "12,145.76 USD", "", ""]
        ]);
        Texts(section).Where(text => !text.EndsWith(')')).ShouldBe(
        [
            "The cost of a holding and its unrealised gain are in the currency the instrument is quoted in. The cost of a purchase holds its brokerage.",
            "Securities quoted in NZD are held at Example Custody Limited.",
            "Securities quoted in USD are held at Example Custody Limited."
        ]);
    }

    [Test]
    public void ALineThatIsNotValued_OrHasNoCost_PrintsNotAvailable()
    {
        var closing = EverydayClosing with
        {
            Lines =
            [
                EverydayClosing.Lines[0] with
                {
                    Status = ValuationLineStatus.NoPrice, PriceAmount = null, PriceCurrency = null, PriceDate = null, MarketValue = null,
                    Value = null, CostStatus = ValuationCostStatus.NotRecorded, Cost = null, CostCurrency = null, UnrealisedGain = null
                }
            ]
        };

        var section = Section(Build(sources: Sources(accounts: [Everyday(closing), UsShares()])), 3);

        Tables(section)[0].Rows[1].ShouldBe(
            ["AAA Alpha Limited", "10,000", "not available", "not available", "not available\nNo price", "not available", "not available"]);
        Texts(section).ShouldContain("This account could not be valued in full.");
    }

    [Test]
    public void ACurrencyWithNoSafekeepingAccount_SaysTheCustodianIsNotRecorded() =>
        Texts(Section(Build(sources: Sources(custodians: new Dictionary<string, string> { ["NZD"] = "Example Custody Limited" })), 3))
            .ShouldContain("The custodian of securities quoted in USD is not recorded.");

    [Test]
    public void AnAccountClosedInThePeriod_HasNoBlock_AndIsNamed()
    {
        var closed = UsShares(UsSharesClosing with { Date = Jun(30) }) with { ClosingDay = Jun(30), ClosedOn = Jun(30) };

        var section = Section(Build(sources: Sources(accounts: [Everyday(), closed])), 3);

        section.Blocks.OfType<StatementText>().Where(text => text.Heading).Select(text => text.Text).ShouldBe(["Everyday (NZD)"]);
        Texts(section).ShouldContain("US shares: closed on 2026-06-30. Its entries are in sections 4 and 5.");
    }
}
