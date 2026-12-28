using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;
using MyWealthV2.Application.Reports.CustomerPerformance;
using static MyWealthV2.Application.UnitTests.Reports.CustomerPerformance.PerformanceReportFixture;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;

/// <summary>Performance-report R14, R16–R28, R32–R35 and §4.8, on the content of the report, with §1.1 as the fixture.</summary>
public class CustomerPerformanceReportTests
{
    private static readonly string[] SectionTitles =
    [
        "1. Summary", "2. About this report", "3. Each month", "4. Each account", "5. Money in and out", "6. Fees, income and tax",
        "7. Exchange rates used", "8. What to know about these figures", "9. Each day"
    ];

    private static PerformanceSection Section(CustomerPerformanceContent content, int number)
    {
        content.Sections.Count.ShouldBe(9);
        return content.Sections[number - 1];
    }

    private static List<string> Texts(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceText>().Select(text => text.Text).ToList();

    private static List<PerformanceTable> Tables(PerformanceSection section) => section.Blocks.OfType<PerformanceTable>().ToList();

    private static List<PerformanceChart> Charts(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceCharts>().SelectMany(row => row.Charts).ToList();

    private static string[] Row(params string[] cells) => cells;

    [Test]
    public void TheHeader_IsThatOfTheSpec()
    {
        var content = Build();

        content.Title.ShouldBe("Performance Report");
        content.Header.ShouldBe(
        [
            "Tenant: North Advisory",
            "Customer: Ned North",
            "Period reported: 2026-06-15 to 2026-07-05 (21 days)",
            "Period asked for: the first valued day to the last valued day",
            "Generated: 2026-07-08 01:15 UTC. Figures read at: 2026-07-08 01:15 UTC",
            "All amounts are in NZD, the reporting currency of North Advisory, unless a currency code is written beside them. A day is a UTC date.",
            "Status: Approximate. 2 days could not be used. See section 8."
        ]);
        (content.CustomerName, content.FooterTitle, content.FooterStatus)
            .ShouldBe(("Ned North", "Performance Report, 2026-06-15 to 2026-07-05", "Approximate"));
    }

    [TestCase("2026-06-01", null, "Period asked for: 2026-06-01 to the last valued day")]
    [TestCase(null, "2026-06-30", "Period asked for: the first valued day to 2026-06-30")]
    [TestCase("2026-06-01", "2026-07-05", "Period asked for: 2026-06-01 to 2026-07-05")]
    public void ThePeriodAskedFor_IsPrintedBesideThePeriodReported(string? from, string? to, string line)
    {
        var snapshot = new CustomerPerformanceBinding(CustomerId, from is null ? null : DateOnly.Parse(from), to is null ? null : DateOnly.Parse(to), "{}");

        var header = Build(snapshot: snapshot).Header;
        header.Count.ShouldBe(7);
        header[3].ShouldBe(line);
    }

    [Test]
    public void TheNineSections_AreInTheirOrder()
    {
        Build().Sections.Select(section => section.Title).ShouldBe(SectionTitles);
    }

    [Test]
    public void TheSummary_HasTheReturnsAndTheAmountsOfTheSpec_ThenTheCharts()
    {
        var summary = Section(Build(), 1);

        var (returns, amounts) = (Tables(summary)[0], Tables(summary)[1]);
        returns.Columns.ShouldBe(["", "After advisory fees", "Before advisory fees"]);
        returns.Rows.ShouldBe([Row("Time-weighted return", "2.4703 %", "2.5136 %"), Row("Money-weighted return", "2.4664 %", "2.5078 %")]);
        amounts.Rows.ShouldBe(
        [
            Row("Value at the start", "0.00"), Row("Money in", "63,460.00"), Row("Money out", "5,000.00"), Row("Gain", "1,501.58"),
            Row("Value at the end (2026-07-05)", "59,961.58"), Row("Advisory fees", "25.11"), Row("Gain before advisory fees", "1,526.69")
        ]);
        Texts(summary).ShouldBeEmpty();
        summary.Blocks.OfType<PerformanceCharts>().Select(row => row.Charts.Select(chart => chart.Title).ToList()).ShouldBe(
        [
            ["Value"],
            ["Return since 2026-06-15, after advisory fees", "Return of each month, after advisory fees"]
        ]);
        summary.Blocks.Last().ShouldBeOfType<PerformanceCharts>();
    }

    [Test]
    public void ThePeriodFromAnOpeningDay_NamesItsDay()
    {
        var amounts = Tables(Section(Build(Read(Jul(2), Jul(5))), 1))[1];

        amounts.Rows[0].ShouldBe(Row("Value at the start (2026-07-01)", "59,824.00"));
    }

    [Test]
    public void TheValueChart_IsGivenEveryDay_TheIncompleteDays_AndTheContributedValue()
    {
        var chart = Charts(Section(Build(), 1)).OfType<PerformanceLineChart>().First().Chart;

        (chart.Width, chart.Height, chart.Kind, chart.MoneyDecimals).ShouldBe((782d, 150d, ChartValueKind.Money, 2));
        chart.Series.Count.ShouldBe(21);
        chart.Series.Where(day => day.Incomplete).Select(day => day.Date).ShouldBe([Jun(29), Jun(30)]);
        chart.Series[^1].ShouldBe(new ChartDay(Jul(5), 59_961.58m));
        chart.Reference!.Select(day => day.Value).Distinct().ShouldBe([60_000.00m, 63_460.00m, 58_460.00m]);
        (chart.SeriesName, chart.ReferenceName, chart.IncompleteLegend).ShouldBe(("Value", "Start value plus net money in", "Incomplete day"));
    }

    [Test]
    public void TheReturnChart_IsGivenTheReturnToDateOfEachDayWithAnIndex()
    {
        var chart = Charts(Section(Build(), 1)).OfType<PerformanceLineChart>().Last().Chart;

        (chart.Width, chart.Height, chart.Kind, chart.GapLegend).ShouldBe((381d, 130d, ChartValueKind.Return, "Across days that could not be used"));
        chart.Series.Count.ShouldBe(19);
        chart.Series.Select(day => day.Date).ShouldNotContain(Jun(29));
        chart.Series[0].ShouldBe(new ChartDay(Jun(15), 0.0000m));
        chart.Series.Single(day => day.Date == Jul(1)).Value.ShouldBe(2.2352m);
        chart.Series[^1].Value.ShouldBe(2.4703m);
        chart.Reference.ShouldBeNull();
    }

    [Test]
    public void TheMonthChart_IsGivenASlotPerMonth_WithTheYearOnTheFirst()
    {
        var chart = Charts(Section(Build(), 1)).OfType<PerformanceBarChart>().Single().Chart;

        (chart.Width, chart.Height).ShouldBe((381d, 130d));
        chart.Slots.ShouldBe([new BarSlot("Jun 2026", 1.0493m), new BarSlot("Jul", 1.4063m)]);
        chart.Legend.ShouldBe("Section 3 says which months are approximate.");
    }

    [Test]
    public void AboutThisReport_HasEveryStatementOfTheExample()
    {
        Texts(Section(Build(), 2)).ShouldBe(
        [
            "This report shows how the accounts held on this platform for you did from 2026-06-15 to 2026-07-05. It is not advice and it is not a tax statement.",
            "Past returns are no guarantee of future returns.",
            "The time-weighted return is the return of the investments, whatever was paid in or taken out. Use it to compare with a market, with another period or with another portfolio.",
            "The money-weighted return is the return your own money earned. It counts when each amount was paid in or taken out, so a large payment before a good month raises it.",
            "After advisory fees: the return after the advisory fees collected from your accounts in the period. Before advisory fees: the same return with those fees added back. Both are after the costs of buying and selling, and before your own tax.",
            "A return for a period of a year or less is not turned into a yearly rate.",
            "Not counted: interest earned and not yet paid, a dividend announced and not yet paid, an advisory fee earned by your adviser and not yet collected, and an advisory fee that is owed and unpaid. A return is a little lower before a payment of income and a little higher before a fee is collected.",
            "Tax withheld for you from interest and dividends (RWT and NRWT), and units cancelled for the tax of a managed fund, are counted as money taken out, not as a loss. Tax kept by another country lowers the return.",
            "This report covers the accounts held on the platform. An account held elsewhere, which your adviser records from outside statements, is not in it.",
            "Money moved between your own accounts on the platform is neither money in nor money out for the total. What an exchange of one currency for another gained or lost against the rate of its day is part of the return.",
            "A value or a payment in another currency is converted to NZD at the exchange rate of its own day. Section 7 lists every rate used. A change of an exchange rate is part of the return of the total; the return of each account in section 4 is in the account's own currency.",
            "A day is a UTC date. A return ends on 2026-07-05 at the latest, the last day your accounts are valued for: the prices of the two days before today can still change.",
            "A day on which a holding had no price, or a currency had no exchange rate, is not used as a value. The return across such days is worked out in one step and is approximate. Section 8 lists these days.",
            "The values of the days in this report do not change. A report made later for the same period can differ only when the reporting currency of the firm was changed, or when a price or an exchange rate was added for a day the firm has not closed."
        ]);
    }

    [Test]
    public void AStatementWithACondition_IsLeftOutWhenItDoesNotHold()
    {
        var texts = Texts(Section(Build(Read(Jul(2), Jul(5))), 2));

        texts.Count.ShouldBe(12);
        texts.ShouldNotContain(text => text.StartsWith("Money moved between your own accounts", StringComparison.Ordinal));
        texts.ShouldNotContain(text => text.StartsWith("A day on which a holding had no price", StringComparison.Ordinal));
        texts.ShouldContain(text => text.StartsWith("A value or a payment in another currency", StringComparison.Ordinal));
    }

    [Test]
    public void EachMonth_IsARowOfSection3()
    {
        var section = Section(Build(), 3);

        var table = Tables(section).Single();
        table.Columns.ShouldBe(
        [
            "Month", "Days", "Value at the end", "Money in", "Money out", "Advisory fees", "Return after advisory fees",
            "Return before advisory fees", "Return to date after advisory fees", "Note"
        ]);
        table.Rows.ShouldBe(
        [
            Row("June 2026", "2026-06-15 to 2026-06-30", "not available", "63,460.00", "5,000.00", "0.00", "1.0493 %", "1.0493 %", "1.0493 %",
                "Up to 2026-06-28. Approximate."),
            Row("July 2026", "2026-07-01 to 2026-07-05", "59,961.58", "0.00", "0.00", "25.11", "1.4063 %", "1.4491 %", "2.4703 %", "Approximate.")
        ]);
        Texts(section).ShouldBe(["A return of a month is time-weighted. The returns of the months, linked, give the return of the period."]);
    }

    [Test]
    public void EachAccount_IsARowOfSection4_InItsOwnCurrency_AndTheExternalAccountsAreNamed()
    {
        var section = Section(Build(), 4);

        Tables(section).Single().Rows.ShouldBe(
        [
            Row("Everyday", "NZD", "2026-06-15 to 2026-07-05", "0.00 NZD", "38,852.25 NZD", "60,000.00 NZD", "22,000.00 NZD", "2.0505 %", "2.0975 %",
                "1.9005 %", "1.9401 %"),
            Row("US shares", "USD", "2026-06-18 to 2026-07-05", "0.00 USD", "12,145.76 USD", "11,860.00 USD", "0.00 USD", "2.3919 %", "2.4280 %",
                "2.5042 %", "2.5415 %")
        ]);
        Texts(section).ShouldBe(
        [
            "Each account is in its own currency and over its own days. Money moved between your accounts is money out of one and money in to the other. The figures of the accounts do not add up to the total.",
            "Not in this report:",
            "Old broker: held elsewhere."
        ]);
    }

    [Test]
    public void AnAccountReturnWithNoFigure_PrintsTheLabelOfItsStatus()
    {
        var read = NzdRead(Jul(1), [0.00m, 0.00m], []);

        var row = Tables(Section(Build(read, names: Names with { ExternalAccounts = [] }), 4)).Single().Rows.Single();

        row.Skip(7).ShouldBe(["not available (Nothing invested)", "not available (Nothing invested)", "not available (Nothing invested)",
            "not available (Nothing invested)"]);
        Texts(Section(Build(read, names: Names with { ExternalAccounts = [] }), 4)).ShouldNotContain("Not in this report:");
    }

    [Test]
    public void EachLeg_IsARowOfSection5_WithWhatItIs()
    {
        var table = Tables(Section(Build(), 5)).Single();

        table.Columns.ShouldBe(["Date", "Account", "Type", "What it is", "Amount", "Value", "Instrument", "Quantity"]);
        table.Rows.ShouldBe(
        [
            Row("2026-06-15", "Everyday", "TransferIn", "Money in", "60,000.00 NZD", "60,000.00", "", ""),
            Row("2026-06-18", "Everyday", "FxConversion", "Moved between your accounts", "-17,000.00 NZD", "-17,000.00", "", ""),
            Row("2026-06-18", "US shares", "FxConversion", "Moved between your accounts", "9,860.00 USD", "16,959.20", "", ""),
            Row("2026-06-22", "US shares", "TransferIn", "Money in", "2,000.00 USD", "3,460.00", "", ""),
            Row("2026-06-29", "Everyday", "TransferOut", "Money out", "-5,000.00 NZD", "-5,000.00", "", ""),
            Row("2026-07-02", "Everyday", "Fee", "Advisory fee", "-17.75 NZD", "-17.75", "", ""),
            Row("2026-07-02", "US shares", "Fee", "Advisory fee", "-4.24 USD", "-7.36", "", "")
        ]);
    }

    [Test]
    public void AReversalTaxAndASecurityFlow_HaveTheirLabels()
    {
        var bbb = Guid.Parse("00000000-0000-0000-0000-0000000000bb");
        var flows = new List<ReturnFlow>
        {
            Deposit(Jul(1), 1_000.00m),
            Leg(Jul(2), 10, N1, "NZD", LegEffect.Flow, -1_000.00m, -1_000.00m, T2, TransactionType.Reversal),
            Leg(Jul(3), 10, N1, "NZD", LegEffect.WithholdingTax, -13.20m, -13.20m, T3, TransactionType.Dividend),
            Leg(Jul(3), 11, N1, "NZD", LegEffect.Flow, 2_550.00m, 2_550.00m, T4, TransactionType.StockIn) with
            {
                InstrumentId = bbb, Quantity = 100m, ValuedFrom = ReturnFlowSource.PriceOfTheDay
            }
        };
        var read = NzdRead(Jul(1), [1_000.00m, 0.00m, 2_550.00m], flows);

        var rows = Tables(Section(Build(read, names: Names with { InstrumentSymbols = new Dictionary<Guid, string> { [bbb] = "BBB" } }), 5)).Single().Rows;

        rows.Select(row => (row[2], row[3])).ShouldBe(
            [("TransferIn", "Money in"), ("Reversal", "Money out"), ("Dividend", "Tax withheld for you"), ("StockIn", "Money in")]);
        rows[3].ShouldBe(Row("2026-07-03", "Everyday", "StockIn", "Money in", "2,550.00 NZD valued at the price of the day", "2,550.00", "BBB", "100"));
    }

    [Test]
    public void ALegWithNoValue_IsNotAvailable_AndTheReportSaysWhy()
    {
        var flows = Flows.Select(flow => flow.TransactionId == T5 ? flow with { Amount = null } : flow).ToList();

        var content = Build(Read(Jun(15), Jul(5), flows));

        Tables(Section(content, 5)).Single().Rows[3][5].ShouldBe("not available");
        const string why = "No return is given: a payment in or out could not be valued. Section 5 shows it as not available.";
        Texts(Section(content, 1)).ShouldBe([why, $"No return is charted: {why}"]);
        Texts(Section(content, 8)).ShouldContain(why);
        content.Status.ShouldBe(PerformanceReportStatus.Incomplete);
    }

    [Test]
    public void NoLeg_IsALineOfSection5()
    {
        var read = NzdRead(Jul(1), [100.00m, 101.00m], [], opening: 100.00m);

        var section = Section(Build(read), 5);

        Tables(section).ShouldBeEmpty();
        Texts(section).ShouldBe(["No money came in or went out in this period."]);
    }

    [Test]
    public void TheFeesIncomeAndTax_AreSums_ForInformation()
    {
        var section = Section(Build(), 6);

        Tables(section).Single().Rows.ShouldBe(
        [
            Row("Advisory fees collected", "25.11"), Row("Costs of buying and selling", "47.25"), Row("Income received, before tax", "0.00"),
            Row("Tax withheld for you (RWT, NRWT and the tax of a managed fund)", "0.00"), Row("Tax kept by other countries", "0.00")
        ]);
        Texts(section).ShouldBe(
        [
            "Advisory fees are listed one by one in section 5. The costs of buying and selling and the tax kept by other countries have lowered both returns. Tax withheld for you is counted as money out."
        ]);
    }

    [Test]
    public void EveryRateUsed_IsARowOfSection7_OnceEach()
    {
        var section = Section(Build(), 7);

        var table = Tables(section).Single();
        table.Columns.ShouldBe(["Currencies", "Date", "Rate", "Source"]);
        table.Rows.ShouldBe(
        [
            Row("USD to NZD", "2026-06-17", "1.715", "Frankfurter"), Row("USD to NZD", "2026-06-18", "1.72", "Frankfurter"),
            Row("USD to NZD", "2026-06-19", "1.725", "Frankfurter"), Row("USD to NZD", "2026-06-22", "1.73", "Frankfurter"),
            Row("USD to NZD", "2026-06-23", "1.728", "Frankfurter"), Row("USD to NZD", "2026-06-24", "1.732", "Frankfurter"),
            Row("USD to NZD", "2026-07-01", "1.74", "Frankfurter"), Row("USD to NZD", "2026-07-02", "1.735", "Frankfurter"),
            Row("USD to NZD", "2026-07-03", "1.738", "Frankfurter")
        ]);
        Texts(section).ShouldBe(["Figures read at 2026-07-08 01:15 UTC"]);
    }

    [Test]
    public void NoOtherCurrency_IsALineOfSection7()
    {
        var read = NzdRead(Jul(1), [100.00m, 101.00m], [], opening: 100.00m);

        var section = Section(Build(read), 7);

        Tables(section).ShouldBeEmpty();
        Texts(section).ShouldBe(["None. Every value and every payment was in NZD.", "Figures read at 2026-07-08 01:15 UTC"]);
    }

    [Test]
    public void WhatToKnow_ListsTheRunsOfIncompleteDays_WithTheirReasons()
    {
        var section = Section(Build(), 8);

        section.Blocks.ShouldBe(
        [
            new PerformanceText("Days that could not be used", Heading: true),
            new PerformanceText("2026-06-29 to 2026-06-30 (2 days): the exchange rate for USD was too old (row of 2026-06-24).")
        ]);
    }

    [Test]
    public void DaysWithOtherReasons_AreRunsOfTheirOwn()
    {
        var read = Example;
        var days = read.Days.Select(day => day.Date == Jun(30) ? day with { MissingAccounts = 1, IncompleteAccounts = 2 } : day).ToList();

        var texts = Texts(Section(Build(read with { Days = days }), 8));

        texts.ShouldBe(
        [
            "Days that could not be used",
            "2026-06-29: the exchange rate for USD was too old (row of 2026-06-24).",
            "2026-06-30: 1 account had no valuation; 2 accounts held something that could not be valued; the exchange rate for USD was too old (row of 2026-06-24)."
        ]);
    }

    [Test]
    public void NothingToKnow_IsALine()
    {
        var read = NzdRead(Jul(1), [100.00m, 101.00m], [], opening: 100.00m);

        Texts(Section(Build(read), 8)).ShouldBe(["Nothing to report."]);
    }

    [Test]
    public void DaysWithNothingInvested_AreCounted_AndTheirGainIsNamed()
    {
        // Income of 10.00 paid into an account that holds nothing, then a deposit.
        var read = NzdRead(Jul(1), [10.00m, 1_020.00m], [Deposit(Jul(2), 1_000.00m)]);

        var content = Build(read);

        Texts(Section(content, 1)).ShouldBe(["10.00 was earned on days on which nothing was invested. It is in the gain and in no time-weighted return."]);
        Texts(Section(content, 8)).ShouldBe(["On 1 day nothing was invested. They are in no return."]);
        Tables(Section(content, 9)).Single().Rows[0][2].ShouldBe("Nothing invested");
    }

    [Test]
    public void EachDay_IsARowOfSection9_WithItsReturnToDate()
    {
        var table = Tables(Section(Build(), 9)).Single();

        table.Columns.ShouldBe(
        [
            "Date", "Value", "Note", "Money in", "Money out", "Advisory fee", "Start value plus net money in", "Return to date after advisory fees",
            "Return to date before advisory fees"
        ]);
        table.Rows.Count.ShouldBe(21);
        table.Rows[0].ShouldBe(Row("2026-06-15", "60,000.00", "", "60,000.00", "0.00", "0.00", "60,000.00", "0.0000 %", "0.0000 %"));
        table.Rows[14].ShouldBe(Row("2026-06-29", "38,470.00", "Incomplete", "0.00", "5,000.00", "0.00", "58,460.00", "not available", "not available"));
        table.Rows[16].ShouldBe(Row("2026-07-01", "59,824.00", "Across 3 days", "0.00", "0.00", "0.00", "58,460.00", "2.2352 %", "2.2352 %"));
        table.Rows[17].ShouldBe(Row("2026-07-02", "59,451.64", "", "0.00", "0.00", "25.11", "58,460.00", "1.5989 %", "1.6418 %"));
        table.Rows[20].ShouldBe(Row("2026-07-05", "59,961.58", "", "0.00", "0.00", "0.00", "58,460.00", "2.4703 %", "2.5136 %"));
    }

    [Test]
    public void AReportWithEveryFigure_IsComplete()
    {
        var content = Build(Read(Jul(2), Jul(5)));

        content.Status.ShouldBe(PerformanceReportStatus.Complete);
        content.Header.Count.ShouldBe(7);
        content.Header[^1].ShouldBe("Status: Complete");
        content.FooterStatus.ShouldBeNull();
    }

    [Test]
    public void AReturnWithNoFigure_MakesTheReportIncomplete_AndItsChartsOfAReturnAreNotDrawn()
    {
        var content = Build(Read(Jun(15), Jun(29)));
        const string why = "No return is given: the value of 2026-06-29, the last day of the period, is incomplete.";

        content.Status.ShouldBe(PerformanceReportStatus.Incomplete);
        (content.Header[^1], content.FooterStatus).ShouldBe(("Status: Incomplete. See section 8.", "Incomplete"));
        var summary = Section(content, 1);
        Tables(summary)[0].Rows.ShouldBe(
            [Row("Time-weighted return", "not available", "not available"), Row("Money-weighted return", "not available", "not available")]);
        Texts(summary).ShouldBe([why, $"No return is charted: {why}"]);
        Charts(summary).Select(chart => chart.Title).ShouldBe(["Value"]);
        Texts(Section(content, 8)).ShouldBe(
        [
            "Days that could not be used", "2026-06-29: the exchange rate for USD was too old (row of 2026-06-24).", "Why a figure is missing", why
        ]);
        Tables(Section(content, 3)).Single().Rows.Single()[9].ShouldBe("Approximate. No day of this month could be used.");
    }

    [Test]
    public void NothingInvested_IsItsOwnSentence()
    {
        var content = Build(NzdRead(Jul(1), [0.00m, 0.00m], []));

        Texts(Section(content, 1)).ShouldBe(
        [
            "No return is given: nothing was invested in this period.",
            "No return is charted: No return is given: nothing was invested in this period."
        ]);
    }

    [Test]
    public void APeriodOfMoreThanAYear_HasTheYearlyRows_AndNoStatementOfIt()
    {
        var from = new DateOnly(2025, 1, 1);
        var totals = Enumerable.Range(0, 400).Select(day => 1_000.00m + day).ToList();
        var content = Build(NzdRead(from, totals, [Deposit(from, 1_000.00m)]));

        var returns = Tables(Section(content, 1))[0];
        returns.Rows.Select(row => row[0]).ShouldBe(["Time-weighted return", "a year", "Money-weighted return", "a year"]);
        returns.Rows[1].Skip(1).ShouldAllBe(cell => cell.EndsWith(" %", StringComparison.Ordinal));
        Texts(Section(content, 2)).ShouldNotContain("A return for a period of a year or less is not turned into a yearly rate.");
        var slots = Charts(Section(content, 1)).OfType<PerformanceBarChart>().Single().Chart.Slots.Select(slot => slot.Label).ToList();
        slots.Take(3).ShouldBe(["Jan 2025", "Feb", "Mar"]);
        slots.Skip(12).ShouldBe(["Jan 2026", "Feb"]);
    }
}
