using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.FeeIncome;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.FeeIncome.FeeReportFixture;

namespace MyWealthV2.Application.UnitTests.Reports.FeeIncome;

/// <summary>Fee-income-report R31–R36, on the content of the report, with §1.1 as the fixture: the header, the status,
/// the fee income, the rows by currency with the rates, and the charges by billing month.</summary>
public class FeeIncomeReportTests
{
    private static readonly string[] SectionTitles =
    [
        "1. Fee income", "2. By currency", "3. Advisory fee charges by billing month", "4. By adviser", "5. By customer",
        "6. Fees taken to 2026-09-30", "7. What to know about these figures"
    ];

    private const string SentenceA1 =
        "Accrued is the advisory fee the days of the period earned. Billed, collected and waived are what was billed, taken from customers' cash and given up on a day of the period, whatever month the fee was for. The fee of a month is billed in the first days of the next month; section 3 shows the charges by the month they are for.";

    private const string SentenceA2 =
        "Brokerage is what the firm charged customers on their trades. What a broker charged the firm for those trades is not on the platform.";

    private const string SentenceB =
        "An amount is converted at the exchange rate of its own day, and an unpaid amount at the rate of the day it is stated for, so the lines above need not add up. Each currency adds up in section 2.";

    internal static PerformanceSection Section(FeeIncomeContent content, int number)
    {
        content.Sections.Select(section => section.Title).ShouldBe(SectionTitles);
        return content.Sections[number - 1];
    }

    internal static List<string> Texts(PerformanceSection section) =>
        section.Blocks.OfType<PerformanceText>().Select(text => text.Text).ToList();

    internal static List<PerformanceTable> Tables(PerformanceSection section) => section.Blocks.OfType<PerformanceTable>().ToList();

    internal static string[] Row(params string[] cells) => cells;

    [Test]
    public void TheHeaderAndTheFooter_AreThoseOfTheSpec()
    {
        var content = Build();

        content.Title.ShouldBe("Fee Income Report");
        content.Header.ShouldBe(
        [
            "Tenant: North Advisory",
            "Period: 2026-07-01 to 2026-09-30 (92 days)",
            "Generated: 2026-10-03 01:15 UTC. Figures read at: 2026-10-03 01:15 UTC",
            "All amounts are in NZD, the reporting currency of North Advisory, unless a currency code is written beside them. A day is a UTC date.",
            "Fees are those of the accounts held on the platform. Accounts held elsewhere are in no figure.",
            "Status: Complete"
        ]);
        (content.Status, content.TenantName, content.FooterTitle, content.FooterStatus)
            .ShouldBe((FeeIncomeReportStatus.Complete, "North Advisory", "Fee Income Report, 2026-07-01 to 2026-09-30", null));
        content.CheckFailure.ShouldBeNull();
    }

    /// <summary>R31: an amount of the firm with no value, or an account not accrued through the last day, makes the
    /// report Incomplete; an accrual of an incomplete day does not.</summary>
    [Test]
    public void AnAmountWithNoValue_OrAnAccountNotAccrued_MakesTheReportIncomplete()
    {
        var example = Example;
        var notValued = Build(example with { Amounts = example.Amounts with { Collected = null, Taken = null } });
        var notAccrued = Build(example with { NotAccruedAccounts = 1 });

        foreach (var content in new[] { notValued, notAccrued })
        {
            content.Status.ShouldBe(FeeIncomeReportStatus.Incomplete);
            content.Header[^1].ShouldBe("Status: Incomplete. See section 7.");
            content.FooterStatus.ShouldBe("Incomplete");
        }

        Build(example with { IncompleteAccruals = 30 }).Status.ShouldBe(FeeIncomeReportStatus.Complete);
    }

    /// <summary>R34, R33 a, b: the lines of section 1, each a field of the amounts, and the sentences under them.</summary>
    [Test]
    public void SectionOne_PrintsTheAmountsOfTheFirm()
    {
        var section = Section(Build(), 1);

        var tables = Tables(section);
        tables.Count.ShouldBe(2);
        tables[0].Columns.ShouldBe(["", "Amount"]);
        tables[0].Rows.ShouldBe([
            Row("Advisory fees collected", "1,456.31"),
            Row("Brokerage charged", "76.25"),
            Row("Fees taken in the period", "1,532.56")
        ]);
        tables[1].Rows.ShouldBe([
            Row("Accrued for the days of the period", "1,688.50"),
            Row("Unpaid at the start (2026-06-30)", "50.00"),
            Row("Billed in the period", "1,555.56"),
            Row("Collected in the period", "-1,456.31"),
            Row("Waived in the period", "-50.00"),
            Row("Unpaid at the end (2026-09-30)", "100.00")
        ]);
        section.Blocks.OfType<PerformanceText>().Where(text => text.Heading).Select(text => text.Text)
            .ShouldBe(["Taken from customers' cash", "The advisory fee"]);
        section.Blocks.OfType<PerformanceText>().Where(text => !text.Heading).Select(text => text.Text).ShouldBe([SentenceA1, SentenceA2, SentenceB]);
    }

    /// <summary>R33 b: with the reporting currency only, the sentence about the rates is not printed.</summary>
    [Test]
    public void SectionOne_WithOneCurrency_HasNoSentenceAboutTheRates()
    {
        Texts(Section(Build(NzdOnly), 1)).ShouldNotContain(SentenceB);
    }

    /// <summary>R31: an amount with no value is "not available", and an accrued amount is rounded away from zero to the
    /// decimal places of its currency.</summary>
    [Test]
    public void AnAmountWithNoValue_IsNotAvailable_AndAnAccruedAmountIsRounded()
    {
        var example = Example;
        var content = Build(example with { Amounts = example.Amounts with { Accrued = 1_688.50500000m, Collected = null, Taken = null } });

        var tables = Tables(Section(content, 1));
        tables[0].Rows[0].ShouldBe(Row("Advisory fees collected", "not available"));
        tables[0].Rows[2].ShouldBe(Row("Fees taken in the period", "not available"));
        tables[1].Rows[0].ShouldBe(Row("Accrued for the days of the period", "1,688.51"));
        tables[1].Rows[3].ShouldBe(Row("Collected in the period", "not available"));
    }

    /// <summary>R35: a row per currency, each in its own currency, the sentence under it, and the rates at each end.</summary>
    [Test]
    public void SectionTwo_HasARowPerCurrency_AndTheRatesAtEachEnd()
    {
        var section = Section(Build(), 2);

        var tables = Tables(section);
        tables.Count.ShouldBe(2);
        tables[0].Columns.ShouldBe(["Currency", "Accrued", "Unpaid at the start", "Billed", "Collected", "Waived", "Unpaid at the end", "Brokerage", "Fees taken"]);
        tables[0].Rows.ShouldBe([
            Row("NZD", "1,380.00", "50.00", "1,280.00", "1,180.00", "50.00", "100.00", "55.00", "1,235.00"),
            Row("USD", "184.00", "0.00", "164.00", "164.00", "0.00", "0.00", "12.50", "176.50")
        ]);
        tables[1].Columns.ShouldBe(["Day", "Currency", "Rate", "Rate date", "Source"]);
        tables[1].Rows.ShouldBe([
            Row("2026-06-30", "USD", "1.65", "2026-06-30", "Frankfurter"),
            Row("2026-09-30", "USD", "1.68", "2026-09-30", "Frankfurter")
        ]);
        Texts(section).ShouldBe([
            "Each row is in its own currency. Unpaid at the start, plus billed, less collected and waived, is unpaid at the end.",
            "Exchange rates at the start and at the end"
        ]);
    }

    /// <summary>R35: a currency with no rate or a rate too old says so, in its own decimal places.</summary>
    [Test]
    public void SectionTwo_SaysWhyACurrencyIsNotConverted()
    {
        var example = Example;
        var jpy = new FeeIncomeCurrency("JPY", 1_000.00000000m, 0m, 500m, 500m, 0m, 0m, 0m, 500m, 500m, 0m, 500m,
            new FeeIncomeRate(FoldLineStatus.NoRate, null),
            new FeeIncomeRate(FoldLineStatus.StaleRate, new StoredRate(0.0112m, D(9, 1), "Frankfurter")));

        var tables = Tables(Section(Build(example with { Currencies = [.. example.Currencies, jpy] }), 2));

        tables[0].Rows[2].ShouldBe(Row("JPY", "1,000", "0", "500", "500", "0", "0", "0", "500"));
        tables[1].Rows.Skip(2).ShouldBe([
            Row("2026-06-30", "JPY", "not converted (no exchange rate)", "", ""),
            Row("2026-09-30", "JPY", "not converted (exchange rate too old)", "2026-09-01", "Frankfurter")
        ]);
    }

    [Test]
    public void SectionTwo_WithNoCurrency_SaysThereIsNoFee()
    {
        var content = Build(Example with { Currencies = [] });

        var section = Section(content, 2);
        Tables(section).ShouldBeEmpty();
        Texts(section).ShouldBe(["No fee in this period."]);
    }

    /// <summary>R36, R33 c: the charges by billing month, each in its own currency, as they were when read.</summary>
    [Test]
    public void SectionThree_HasTheChargesByBillingMonth()
    {
        var section = Section(Build(), 3);

        var table = Tables(section).ShouldHaveSingleItem();
        table.Columns.ShouldBe(["Month", "Currency", "Charges", "Billed", "Collected", "Waived", "Unpaid"]);
        table.Rows.ShouldBe([
            Row("2026-07", "NZD", "2", "465.00", "465.00", "0.00", "0.00"),
            Row("2026-07", "USD", "1", "62.00", "62.00", "0.00", "0.00"),
            Row("2026-08", "NZD", "2", "465.00", "365.00", "0.00", "100.00"),
            Row("2026-08", "USD", "1", "62.00", "62.00", "0.00", "0.00"),
            Row("2026-09", "NZD", "2", "450.00", "300.00", "0.00", "150.00"),
            Row("2026-09", "USD", "1", "60.00", "60.00", "0.00", "0.00")
        ]);
        Texts(section).ShouldBe([
            "As the charges were at 2026-10-03 01:15 UTC: a charge that was collected or waived after 2026-09-30 is shown as collected or waived. A charge counts in the month its days end in. Each row is in its own currency."
        ]);
    }

    [Test]
    public void SectionThree_WithNoCharge_SaysSo()
    {
        var section = Section(Build(Example with { Charges = [] }), 3);

        Tables(section).ShouldBeEmpty();
        Texts(section).ShouldBe(["No advisory fee charge is for a month of this period."]);
    }
}
