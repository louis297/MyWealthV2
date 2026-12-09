using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement.FundsReportFixture;
using static MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement.FundsUnderManagementReportTests;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement;

/// <summary>Funds-under-management-report R29, R38–R41, on the content of the report, with §1.1 as the fixture: the
/// largest payments, the rates at each end, what to know, each day, and the two checks.</summary>
public class FundsUnderManagementReportSectionsTests
{
    private static readonly string[] AlwaysSaid =
    [
        "Income earned and not yet paid, and advisory fees accrued and not yet collected, are in no figure.",
        "Money a customer moved between two of their own accounts, or exchanged into another currency, is not paid in or paid out.",
        "This report is the platform's own record. It is not a report under a regulation, and it is not advice."
    ];

    [Test]
    public void SectionFour_ListsThePaymentsInAndOut_WithTheirCustomerAdviserAndAccount()
    {
        var section = Section(Build(), 4);

        var columns = new[] { "Date", "Customer", "Adviser", "Account", "What", "Amount", "Value" };
        var tables = Tables(section);
        tables.Select(table => table.Columns).ShouldBe([columns, columns]);
        tables[0].Rows.ShouldBe(
        [
            Row("2026-06-15", "Ned North", "Ann Adviser", "Everyday", "Deposit", "60,000.00", "60,000.00"),
            Row("2026-06-22", "Ned North", "Ann Adviser", "US shares", "Deposit", "2,000.00 USD", "3,460.00")
        ]);
        tables[1].Rows.ShouldBe(
        [
            Row("2026-06-29", "Ned North", "Ann Adviser", "Everyday", "Payment", "-5,000.00", "-5,000.00"),
            Row("2026-06-24", "Bea Customer", "Ben Adviser", "Savings", "Payment", "-2,000.00", "-2,000.00")
        ]);
        Texts(section).ShouldBe(["Paid in", "Paid out", "The ten largest of each. Tax withheld and advisory fees are not listed."]);
    }

    [Test]
    public void SectionFour_NamesASecurityFlow_AnEmptyTable_AndThePaymentsWithNoValue()
    {
        var example = Example;
        var stockIn = example.LargestFlows.In[0] with
        {
            Type = TransactionType.StockIn, Amount = 9_000.00m, Value = 9_000.00m, InstrumentId = Aaa, Quantity = 100.50000000m
        };
        var reversal = example.LargestFlows.In[1] with { Type = TransactionType.Reversal };

        var section = Section(Build(example with { LargestFlows = new MovementLargestFlows([stockIn, reversal], [], 2) }), 4);

        Tables(section)[0].Rows.Select(row => row[4]).ShouldBe(["Securities in 100.5 AAA", "Reversal"]);
        Tables(section).Count.ShouldBe(1);
        Texts(section).ShouldBe(
        [
            "Paid in", "Paid out", "None in this period.", "2 payments of this period have no value and are not listed.",
            "The ten largest of each. Tax withheld and advisory fees are not listed."
        ]);
    }

    [TestCase(TransactionType.TransferIn, "Deposit")]
    [TestCase(TransactionType.TransferOut, "Payment")]
    [TestCase(TransactionType.StockIn, "Securities in")]
    [TestCase(TransactionType.StockOut, "Securities out")]
    [TestCase(TransactionType.Opening, "Opening balance")]
    [TestCase(TransactionType.OpeningHoldings, "Opening holdings")]
    [TestCase(TransactionType.CloseOut, "Close-out")]
    [TestCase(TransactionType.Adjustment, "Adjustment")]
    [TestCase(TransactionType.InternalTransfer, "Transfer")]
    [TestCase(TransactionType.FxConversion, "Currency exchange")]
    [TestCase(TransactionType.Reversal, "Reversal")]
    public void EachTypeOfPayment_HasItsLabel(TransactionType type, string label)
    {
        var example = Example;
        var flow = example.LargestFlows.In[0] with { Type = type };

        Tables(Section(Build(example with { LargestFlows = new MovementLargestFlows([flow], [], 0) }), 4))[0].Rows.Single()[4].ShouldBe(label);
    }

    [Test]
    public void SectionFive_HasTheRatesOfEachEnd_OrSaysThereAreNone()
    {
        var section = Section(Build(), 5);

        Tables(section).ShouldHaveSingleItem().Columns.ShouldBe(["Day", "Currency", "Total", "Rate", "Rate date", "Source", "Value"]);
        Tables(section)[0].Rows.ShouldBe([Row("2026-07-05", "USD", "12,145.76", "1.738", "2026-07-03", "Frankfurter", "21,109.33")]);
        Texts(section).ShouldBe(["A payment is converted at the rate of its own day.", "Figures read at 2026-07-08 01:15 UTC"]);

        var example = Example;
        var none = Section(Build(example with { End = example.Start }), 5);
        Tables(none).ShouldBeEmpty();
        Texts(none).ShouldBe(["None. Every value was in NZD.", "Figures read at 2026-07-08 01:15 UTC"]);
    }

    [Test]
    public void SectionFive_SaysWhyALineIsNotConverted()
    {
        var example = Example;
        var lines = example.End.Day.Fold.Lines.Select(line => line.Currency == "USD" ? line with { Status = FoldLineStatus.StaleRate, Value = null } : line).ToList();
        var end = example.End with { Day = example.End.Day with { Fold = example.End.Day.Fold with { Lines = lines } } };

        Tables(Section(Build(example with { End = end }), 5))[0].Rows.Single()[^1].ShouldBe("not converted (exchange rate too old)");
    }

    [Test]
    public void SectionSix_ListsTheDaysThatCouldNotBeUsed_AndAlwaysWhatIsInNoFigure()
    {
        Texts(Section(Build(), 6)).ShouldBe(
        [
            "Days that could not be used",
            "2026-06-29 to 2026-06-30 (2 days): USD not converted (exchange rate too old).",
            "They change no figure of section 1; the chart marks them.",
            .. AlwaysSaid
        ]);
    }

    [Test]
    public void SectionSix_SaysWhyAFigureIsMissing_ForAnEndThatIsNotComplete_AndAPaymentWithNoValue()
    {
        var example = Example;
        var end = example.End with { Day = example.End.Day with { Complete = false, IncompleteAccounts = 1, MissingAccounts = 2 } };
        var content = Build(example with
        {
            End = end,
            Amounts = example.Amounts with { MoneyIn = null, MoneyOut = null, NetFlow = null, Gain = null, GainBeforeAdvisoryFees = null },
            Days = example.Days.Select(day => day.Day.Date < Jun(29) ? day with { Day = Folded(Jun(15)) with { Date = day.Day.Date } } : day).ToList()
        });

        var texts = Texts(Section(content, 6));
        texts.Take(5).ShouldBe(
        [
            "Why a figure is missing",
            "2026-07-05: 1 account not fully valued; 2 accounts not valued yet.",
            "No investment result is given for a period that starts or ends on such a day.",
            "A payment of this period could not be valued, so paid in and paid out could not be added up.",
            "Days that could not be used"
        ]);
        texts[^3..].ShouldBe(AlwaysSaid);
    }

    [Test]
    public void SectionSeven_HasARowPerDay_TheFiguresOfTheChart()
    {
        var table = Tables(Section(Build(), 7)).ShouldHaveSingleItem();

        table.Columns.ShouldBe(
            ["Date", "Funds under management", "Accounts", "Note", "Paid in", "Paid out", "Advisory fees", "Start value plus net money in"]);
        table.Rows.Count.ShouldBe(21);
        table.Rows[0].ShouldBe(Row("2026-06-15", "85,000.00", "2", "", "60,000.00", "0.00", "0.00", "85,000.00"));
        table.Rows[14].ShouldBe(Row("2026-06-29", "61,650.00", "3", "Incomplete", "0.00", "5,000.00", "0.00", "81,460.00"));
        table.Rows[^1].ShouldBe(Row("2026-07-05", "83,371.58", "3", "", "0.00", "0.00", "0.00", "81,460.00"));
    }

    [Test]
    public void TheTwoChecks_PassOnTheExample_AndEachFailureIsNamed()
    {
        var example = Example;
        Build().CheckFailure.ShouldBeNull();

        var movement = Build(example with { End = example.End with { Day = example.End.Day with { Total = 83_371.59m } } });
        movement.CheckFailure.ShouldBe("The figures of this report do not add up: the movement.");

        var currency = Build(example with { Currencies = [example.Currencies[0], example.Currencies[1] with { EndTotal = 12_145.77m }] });
        currency.CheckFailure.ShouldBe("The figures of this report do not add up: the row of USD.");

        var notGiven = Build(example with
        {
            End = example.End with { Day = example.End.Day with { Total = 1m } },
            Amounts = example.Amounts with { GainBeforeAdvisoryFees = null },
            Currencies = [example.Currencies[0], example.Currencies[1] with { EndTotal = 1m, Gain = null, GainBeforeAdvisoryFees = null }]
        });
        notGiven.CheckFailure.ShouldBeNull();
    }
}
