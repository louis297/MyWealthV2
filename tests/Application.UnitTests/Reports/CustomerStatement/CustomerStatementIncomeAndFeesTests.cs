using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.CustomerStatement.StatementFixture;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerStatement;

/// <summary>Customer-statement R20, R21, R24, R26: the income and the tax, the fees, and a period with no entry.</summary>
public class CustomerStatementIncomeAndFeesTests
{
    private static readonly Guid InterestId = Guid.Parse("1a2b3c4d-0000-4000-8000-000000000001");
    private static readonly Guid DividendId = Guid.Parse("2b3c4d5e-0000-4000-8000-000000000002");
    private static readonly Guid ReversalId = Guid.Parse("3c4d5e6f-0000-4000-8000-000000000003");

    private static TransactionDto Interest => Transaction(InterestId, Jun(30), "Interest",
        [
            Cash(N1, "Everyday", "Principal", 12.34m, "NZD"),
            Cash(N1, "Everyday", "Tax", -4.07m, "NZD", tax: TaxDetail("Rwt", 33m, 12.34m, 4.07m, "NZD"))
        ],
        interest: new TransactionInterestDto { PeriodFrom = "2026-06-01", PeriodTo = "2026-06-30", Days = 30, AccruedAmount = 12.34m, GrossAmount = 12.34m });

    private static TransactionDto Dividend => Transaction(DividendId, Jun(20), "Dividend",
        [
            Cash(U1, "US shares", "Principal", 100.00m, "USD"),
            Cash(U1, "US shares", "Reinvestment", -60.00m, "USD"),
            Cash(U1, "US shares", "Tax", -15.00m, "USD", tax: TaxDetail("ForeignWithholding", 15m, 100.00m, 15.00m, "USD"))
        ],
        [Security(U1, "US shares", Bbb, "BBB", "Beta Inc", 0.4m)],
        dividend: new TransactionDividendDto(null, new TransactionDividendInstrumentDto(Bbb, "BBB", "Beta Inc"), 50m, 2.00m, "USD",
            "Foreign", 1.50m, 0.4m, 150.00m, "2026-06-10", null, "2026-06-20"));

    [Test]
    public void SectionSix_WithNoIncome_SaysSo()
    {
        var section = Section(Build(), 6);

        Tables(section).ShouldBeEmpty();
        Texts(section).ShouldBe(
        [
            "No income was paid in this period.",
            "This is not a tax statement. The Tax Year Income Summary has the income of a tax year."
        ]);
    }

    [Test]
    public void SectionSix_IsARowPerInterestAndDividend_ThenTheThreeSumsOfTheRead()
    {
        var section = Section(Build(sources: Sources(transactions: [Dividend, Interest])), 6);

        var tables = Tables(section);
        tables[0].Columns.ShouldBe(["Date", "Account", "What", "Income before tax", "Tax", "Imputation credit", "Reinvested"]);
        tables[0].Rows.ShouldBe(
        [
            ["2026-06-20", "US shares", "Dividend BBB: 50 at 2 USD per share", "100.00 USD", "Foreign tax 15 %: 15.00 USD", "1.50 USD",
                "60.00 USD for 0.4 BBB"],
            ["2026-06-30", "Everyday", "Interest for 2026-06-01 to 2026-06-30 (30 days)", "12.34", "RWT 33 %: 4.07", "", ""]
        ]);
        tables[1].Rows.ShouldBe(
        [
            ["Income received, before tax", "0.00"],
            ["Tax withheld for you (RWT, NRWT and the tax of a managed fund)", "0.00"],
            ["Tax kept by other countries", "0.00"]
        ]);
        Texts(section).ShouldBe(["This is not a tax statement. The Tax Year Income Summary has the income of a tax year."]);
    }

    [Test]
    public void AReversalOfIncome_IsARowWithNegativeAmounts()
    {
        var reversal = Transaction(ReversalId, Jul(1), "Reversal",
            [
                Cash(N1, "Everyday", "Principal", -12.34m, "NZD"),
                Cash(N1, "Everyday", "Tax", 4.07m, "NZD", tax: TaxDetail("Rwt", 33m, 12.34m, 4.07m, "NZD"))
            ],
            original: InterestId);

        var rows = Tables(Section(Build(sources: Sources(transactions: [Interest, reversal],
            originals: new Dictionary<Guid, TransactionDto> { [InterestId] = Interest })), 6))[0].Rows;

        rows[1].ShouldBe(["2026-07-01", "Everyday", "Reversal of 1a2b3c4d, 2026-06-30: Interest for 2026-06-01 to 2026-06-30 (30 days)", "-12.34",
            "RWT 33 %: -4.07", "", ""]);
    }

    [Test]
    public void SectionSeven_IsARowPerFee_ThenTheThreeSums()
    {
        var section = Section(Build(), 7);

        var tables = Tables(section);
        tables[0].Columns.ShouldBe(["Date", "Account", "Fee", "Charged on", "Worked out on", "Amount"]);
        tables[0].Rows.ShouldBe(
        [
            ["2026-06-16", "Everyday", "Brokerage", "Buy 10,000 AAA", "20,000.00 NZD", "30.00"],
            ["2026-06-19", "US shares", "Brokerage", "Buy 50 BBB", "7,500.00 USD", "10.00 USD"],
            ["2026-07-02", "Everyday", "Advisory fee", "2026-06-15 to 2026-06-30 (16 days)", "45,865.63 NZD", "17.75"],
            ["2026-07-02", "US shares", "Advisory fee", "2026-06-17 to 2026-06-30 (14 days)", "11,062.50 USD", "4.24 USD"]
        ]);
        tables[1].Rows.ShouldBe([["Advisory fees", "25.11"], ["Brokerage", "47.25"], ["Total fees", "72.36"]]);
        Texts(section).ShouldBe(
        [
            "A fee in another currency is counted in the totals at the exchange rate of its day. An advisory fee is charged for a calendar month after it has ended."
        ]);
    }

    [Test]
    public void AReversedFee_IsARowWithANegativeAmount()
    {
        var fee = Ledger[6];
        var reversal = Transaction(ReversalId, Jul(3), "Reversal",
            [Cash(N1, "Everyday", "Fee", 17.75m, "NZD", fee: Fee("Advisory", 45_865.63m, 17.75m, "NZD"))], original: fee.Id);

        var rows = Tables(Section(Build(sources: Sources(transactions: [fee, reversal],
            originals: new Dictionary<Guid, TransactionDto> { [fee.Id] = fee })), 7))[0].Rows;

        rows[1].ShouldBe(["2026-07-03", "Everyday", "Advisory fee", "Reversal of e90f3a66, 2026-07-02: 2026-06-15 to 2026-06-30 (16 days)",
            "45,865.63 NZD", "-17.75"]);
    }

    [Test]
    public void AnEmptyPeriod_HasTheThreeFirstSections_AndASentenceForEachOther()
    {
        var read = PerformanceReportFixture.NzdRead(Jun(15), [1_000.00m], [PerformanceReportFixture.Deposit(Jun(15), 1_000.00m)]);
        var everyday = Everyday(new StatementValuation(Jun(15), 1_000.00m, 0m, 1_000.00m, [])) with
        {
            ClosingDay = Jun(15), FirstDay = Jun(14), OpeningDay = Jun(14), Opening = new StatementValuation(Jun(14), 1_000.00m, 0m, 1_000.00m, [])
        };

        var content = Build(read, Sources(accounts: [everyday], transactions: []), new CustomerStatementBinding(CustomerId, Jun(15), Jun(15), "{}"));

        content.Sections.Count.ShouldBe(7);
        Tables(Section(content, 4)).Single().Rows[1].ShouldBe(["", "", "No entries in this period.", "", ""]);
        Texts(Section(content, 5)).ShouldBe(["No securities came in or went out in this period."]);
        Texts(Section(content, 6))[0].ShouldBe("No income was paid in this period.");
        Texts(Section(content, 7))[0].ShouldBe("No fee was charged in this period.");
    }
}
