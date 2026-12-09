using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.FundsUnderManagement;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement.FundsReportFixture;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement;

/// <summary>Funds-under-management-report R31–R37, on the content of the report, with §1.1 as the fixture: the header,
/// the movement and its chart, the rows by currency and by adviser, and the status.</summary>
public class FundsUnderManagementReportTests
{
    private static readonly string[] SectionTitles =
    [
        "1. Movement", "2. By currency", "3. By adviser", "4. Largest payments in and out", "5. Exchange rates at the start and at the end",
        "6. What to know about these figures", "7. Each day"
    ];

    private const string ResultSentence =
        "The investment result is what changed the value and was not paid in, paid out or taken as an advisory fee: prices, income, brokerage, foreign tax and exchange rates.";

    internal static PerformanceSection Section(FundsUnderManagementContent content, int number)
    {
        content.Sections.Select(section => section.Title).ShouldBe(SectionTitles);
        return content.Sections[number - 1];
    }

    internal static List<string> Texts(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceText>().Select(text => text.Text).ToList();

    internal static List<PerformanceTable> Tables(PerformanceSection section) => section.Blocks.OfType<PerformanceTable>().ToList();

    internal static List<PerformanceLineChart> Charts(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceCharts>().SelectMany(row => row.Charts).OfType<PerformanceLineChart>().ToList();

    internal static string[] Row(params string[] cells) => cells;

    [Test]
    public void TheHeaderAndTheFooter_AreThoseOfTheSpec()
    {
        var content = Build();

        content.Title.ShouldBe("Funds Under Management Report");
        content.Header.ShouldBe(
        [
            "Tenant: North Advisory",
            "Period: 2026-06-15 to 2026-07-05 (21 days)",
            "Generated: 2026-07-08 01:15 UTC. Figures read at: 2026-07-08 01:15 UTC",
            "All amounts are in NZD, the reporting currency of North Advisory, unless a currency code is written beside them. A day is a UTC date.",
            "Funds under management are the accounts held on the platform. Accounts held elsewhere are in no figure.",
            "Status: Complete"
        ]);
        (content.Status, content.TenantName, content.FooterTitle, content.FooterStatus)
            .ShouldBe((FundsUnderManagementReportStatus.Complete, "North Advisory", "Funds Under Management Report, 2026-06-15 to 2026-07-05", null));
        content.CheckFailure.ShouldBeNull();
    }

    [Test]
    public void AnIncompleteEnd_OrAnAmountWithNoValue_MakesTheReportIncomplete()
    {
        var example = Example;
        var incompleteEnd = Build(example with { End = Incomplete(example.End), Amounts = example.Amounts with { Gain = null, GainBeforeAdvisoryFees = null } });
        var notValued = Build(example with { Amounts = example.Amounts with { MoneyIn = null, NetFlow = null, Gain = null, GainBeforeAdvisoryFees = null } });

        foreach (var content in new[] { incompleteEnd, notValued })
        {
            content.Status.ShouldBe(FundsUnderManagementReportStatus.Incomplete);
            content.Header[^1].ShouldBe("Status: Incomplete. See section 6.");
            content.FooterStatus.ShouldBe("Incomplete");
        }
    }

    [Test]
    public void AnIncompleteDayInsideThePeriod_AndAnAdvisersMissingFigure_LeaveTheReportComplete()
    {
        var example = Example;
        var content = Build(example with
        {
            ByAdviser = [example.ByAdviser[0] with { Amounts = example.ByAdviser[0].Amounts with { Gain = null } }, example.ByAdviser[1]]
        });

        example.Days.Count(day => !day.Day.Complete).ShouldBe(2);
        content.Status.ShouldBe(FundsUnderManagementReportStatus.Complete);
    }

    [Test]
    public void SectionOne_HasTheSixLinesThatAddUp_AndWhatIsUnderThem()
    {
        var section = Section(Build(), 1);

        var tables = Tables(section);
        tables[0].Rows.ShouldBe(
        [
            Row("Funds under management at the start (2026-06-14)", "25,000.00"),
            Row("Paid in", "63,460.00"),
            Row("Paid out", "-7,000.00"),
            Row("Investment result before advisory fees", "1,947.09"),
            Row("Advisory fees", "-35.51"),
            Row("Funds under management at the end (2026-07-05)", "83,371.58")
        ]);
        Texts(section).ShouldBe(
        [
            "Net paid in: 56,460.00",
            "In the investment result: income 0.00, brokerage 47.25, foreign tax 0.00.",
            ResultSentence,
            "Customers and accounts"
        ]);
        tables[1].Columns.ShouldBe(["", "At the start", "At the end"]);
        tables[1].Rows.ShouldBe([Row("Customers", "1", "2"), Row("Accounts", "1", "3")]);
    }

    [Test]
    public void SectionOne_NamesTheTaxWithheld_AndMarksATotalThatIsNotComplete_AndAnAmountThatIsNotAvailable()
    {
        var example = Example;
        var content = Build(example with
        {
            End = Incomplete(example.End),
            Amounts = example.Amounts with { WithholdingTax = 12.50m, Gain = null, GainBeforeAdvisoryFees = null }
        });

        var section = Section(content, 1);
        Tables(section)[0].Rows.Select(row => row[1]).ShouldBe(["25,000.00", "63,460.00", "-7,000.00", "not available", "-35.51", "83,371.58 incomplete"]);
        Texts(section).ShouldContain("Paid out holds 12.50 of tax withheld and paid for customers.");
    }

    [Test]
    public void TheChart_DrawsTheTotalOfEachDay_TheIncompleteDaysMarked_AndTheContributedValueInSteps()
    {
        var chart = Charts(Section(Build(), 1)).ShouldHaveSingleItem();

        chart.Title.ShouldBe("Funds under management");
        var line = chart.Chart;
        (line.Width, line.Height, line.Kind, line.MoneyDecimals).ShouldBe((782d, 150d, ChartValueKind.Money, 2));
        line.Series.Count.ShouldBe(21);
        line.Series.Where(day => day.Incomplete).Select(day => day.Date).ShouldBe([Jun(29), Jun(30)]);
        line.Series.Single(day => day.Date == Jul(5)).Value.ShouldBe(83_371.58m);
        line.Reference!.Select(day => day.Value).Distinct().ShouldBe([85_000.00m, 88_460.00m, 86_460.00m, 81_460.00m]);
        (line.SeriesName, line.ReferenceName, line.IncompleteLegend)
            .ShouldBe(("Funds under management", "Start value plus net money in", "Incomplete day"));
    }

    [Test]
    public void TheReferenceLine_IsNotDrawnOnADayWithNoContributedValue()
    {
        var example = Example;
        var days = example.Days.Select(day => day.Day.Date >= Jun(22) ? day with { Contributed = null } : day).ToList();

        var line = Charts(Section(Build(example with { Days = days }), 1)).Single().Chart;

        line.Reference!.Select(day => day.Date).ShouldBe(Enumerable.Range(0, 7).Select(i => Jun(15).AddDays(i)));
        var none = Charts(Section(Build(example with { Days = example.Days.Select(day => day with { Contributed = null }).ToList() }), 1)).Single().Chart;
        none.Reference.ShouldBeNull();
    }

    [Test]
    public void WithNoAccountOnAnyDay_TheChartIsNotDrawn()
    {
        var example = Example;
        var empty = example.Days.Select(day => day with { Day = day.Day with { Accounts = 0 } }).ToList();

        var section = Section(Build(example with { Days = empty }), 1);

        Charts(section).ShouldBeEmpty();
        Texts(section).ShouldContain("No funds under management in this period.");
    }

    [Test]
    public void SectionTwo_HasARowPerCurrency_InItsOwnCurrency_WithTheRateAtTheEnd()
    {
        var section = Section(Build(), 2);

        var table = Tables(section).ShouldHaveSingleItem();
        table.Columns.ShouldBe(
        [
            "Currency", "At the start", "Paid in", "Paid out", "Exchanged", "Result before advisory fees", "Advisory fees", "At the end",
            "Rate at the end", "At the end in NZD"
        ]);
        table.Rows.ShouldBe(
        [
            Row("NZD", "25,000.00", "60,000.00", "7,000.00", "-17,000.00", "1,290.40", "28.15", "62,262.25", "", "62,262.25"),
            Row("USD", "0.00", "2,000.00", "0.00", "+9,860.00", "290.00", "4.24", "12,145.76", "1.738 (2026-07-03)", "21,109.33")
        ]);
        Texts(section).ShouldBe(
            ["Each row is in its own currency and adds up on its own. Exchanged is money customers exchanged from or into the currency inside the firm."]);
    }

    [Test]
    public void SectionTwo_SaysWhyACurrencyIsNotConverted_AndWithTheReportingCurrencyAloneHasNoRate()
    {
        var example = Example;
        var stale = example.End.Day.Fold.Lines.Select(line => line.Currency == "USD" ? line with { Status = FoldLineStatus.StaleRate, Value = null } : line).ToList();
        var noRate = example.End.Day.Fold.Lines.Select(line => line.Currency == "USD" ? line with { Status = FoldLineStatus.NoRate, Fx = null, Value = null } : line).ToList();
        string UsdCell(IReadOnlyList<FoldLine> lines) =>
            Tables(Section(Build(example with { End = example.End with { Day = example.End.Day with { Fold = example.End.Day.Fold with { Lines = lines } } } }), 2))[0]
                .Rows[1][^1];

        UsdCell(stale).ShouldBe("not converted (exchange rate too old)");
        UsdCell(noRate).ShouldBe("not converted (no exchange rate)");

        var nzdOnly = example with { Currencies = [example.Currencies[0]] };
        var section = Section(Build(nzdOnly with
        {
            End = example.End with { Day = Folded(Jun(14)) }
        }), 2);
        Tables(section)[0].Columns.ShouldBe(
            ["Currency", "At the start", "Paid in", "Paid out", "Exchanged", "Result before advisory fees", "Advisory fees", "At the end"]);
        Texts(section).ShouldBeEmpty();
    }

    [Test]
    public void SectionThree_HasARowPerAdviser_AndTheFirm_AndTheSentencesOfTheAdviserOfNow()
    {
        var section = Section(Build(), 3);

        var table = Tables(section).ShouldHaveSingleItem();
        table.Columns.ShouldBe(
            ["Adviser", "Customers", "Accounts", "At the start", "Paid in", "Paid out", "Result before advisory fees", "Advisory fees", "At the end"]);
        table.Rows.ShouldBe(
        [
            Row("Ann Adviser", "0 → 1", "0 → 2", "0.00", "63,460.00", "5,000.00", "1,526.69", "25.11", "59,961.58"),
            Row("Ben Adviser", "1 → 1", "1 → 1", "25,000.00", "0.00", "2,000.00", "420.40", "10.40", "23,410.00"),
            Row("The firm", "1 → 2", "1 → 3", "25,000.00", "63,460.00", "7,000.00", "1,947.09", "35.51", "83,371.58")
        ]);
        Texts(section).ShouldBe(
        [
            "A customer counts under the adviser they are assigned to on 2026-07-08, for the whole period. The platform keeps no history of assignments.",
            "A row can differ from the line of the firm by a rounding of an exchange rate."
        ]);
    }

    [Test]
    public void SectionThree_MarksAnAdvisersIncompleteTotal_AndWithNoAdviserSaysSo()
    {
        var example = Example;
        var ann = example.ByAdviser[0] with { End = example.ByAdviser[0].End with { Complete = false }, Amounts = example.ByAdviser[0].Amounts with { GainBeforeAdvisoryFees = null } };

        var rows = Tables(Section(Build(example with { ByAdviser = [ann, example.ByAdviser[1]] }), 3))[0].Rows;
        (rows[0][6], rows[0][8]).ShouldBe(("not available", "59,961.58 incomplete"));

        var none = Section(Build(example with { ByAdviser = [] }), 3);
        Tables(none).ShouldBeEmpty();
        Texts(none).ShouldBe(["No adviser has a customer with an account held on the platform in this period."]);
    }
}
