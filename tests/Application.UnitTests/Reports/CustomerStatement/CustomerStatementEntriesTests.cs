using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.CustomerStatement.StatementFixture;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerStatement;

/// <summary>Customer-statement R18, R19, R22–R25: the cash entries and the security entries of each account, with what
/// each entry is and where it came from or went.</summary>
public class CustomerStatementEntriesTests
{
    private static readonly Guid Other = Guid.Parse("0a0b0c0d-9999-4999-8999-999999999999");

    private static StatementTable CashTable(CustomerStatementContent content, int account = 0) => Tables(Section(content, 4))[account];

    private static StatementTable SecurityTable(CustomerStatementContent content) => Tables(Section(content, 5)).Single();

    /// <summary>The statement of "Everyday" alone, with <paramref name="transactions"/> as its entries.</summary>
    private static CustomerStatementContent EverydayWith(
        IReadOnlyList<TransactionDto> transactions,
        IReadOnlyDictionary<Guid, TransactionDto>? originals = null,
        StatementAccount? account = null) =>
        Build(sources: Sources(accounts: [account ?? Everyday()], transactions: transactions, originals: originals));

    /// <summary>The text of the first line of "Everyday" after its opening balance.</summary>
    private static (string Entry, string What, string Amount) FirstEntry(CustomerStatementContent content)
    {
        var row = CashTable(content).Rows[1];
        return (row[2], row[3], row[4]);
    }

    [Test]
    public void SectionFour_IsOneLinePerCashLeg_BetweenTheTwoBalances()
    {
        var content = Build();

        Section(content, 4).Blocks.OfType<StatementText>().Where(text => text.Heading).Select(text => text.Text)
            .ShouldBe(["Everyday (NZD)", "US shares (USD)"]);
        CashTable(content).Columns.ShouldBe(["Date", "Ref", "Entry", "What", "Amount (NZD)"]);
        CashTable(content).Rows.ShouldBe(
        [
            ["", "", "Opening balance", "Opened 2026-06-15", "0.00"],
            ["2026-06-15", "3f9a12c4", "Deposit", "From J Smith, account ••••4821, reference \"SMITH J 10482\", value date 2026-06-15", "60,000.00"],
            ["2026-06-16", "77b0e2d1", "Buy", "10,000 AAA at 2, trade date 2026-06-16, settlement date 2026-06-18, broker reference CN-55012", "-20,000.00"],
            ["2026-06-16", "77b0e2d1", "Brokerage", "Charged by Demo Wealth Limited, worked out on 20,000.00 NZD", "-30.00"],
            ["2026-06-18", "a41c9e07", "Currency exchange", "To US shares: 9,860.00 USD at 0.58 USD per NZD", "-17,000.00"],
            ["2026-06-29", "c2d85b3e", "Payment", "To J Smith, account ••••4821, reference \"WD-20481\", value date 2026-06-29", "-5,000.00"],
            ["2026-07-02", "e90f3a66", "Advisory fee",
                "Charged by Demo Wealth Limited for 2026-06-15 to 2026-06-30 (16 days), worked out on an average value of 45,865.63 NZD", "-17.75"],
            ["", "", "Closing balance (2026-07-05)", "", "17,952.25"]
        ]);
        CashTable(content, 1).Columns[^1].ShouldBe("Amount (USD)");
        CashTable(content, 1).Rows.ShouldBe(
        [
            ["", "", "Opening balance", "Opened 2026-06-17", "0.00"],
            ["2026-06-18", "a41c9e07", "Currency exchange", "From Everyday: 17,000.00 NZD at 0.58 USD per NZD", "9,860.00"],
            ["2026-06-19", "5b6c7d8e", "Buy", "50 BBB at 150, trade date 2026-06-19, settlement date 2026-06-23, broker reference CN-55013", "-7,500.00"],
            ["2026-06-19", "5b6c7d8e", "Brokerage", "Charged by Demo Wealth Limited, worked out on 7,500.00 USD", "-10.00"],
            ["2026-06-22", "6c7d8e9f", "Deposit", "From J Smith, reference \"SMITH J USD\", value date 2026-06-22", "2,000.00"],
            ["2026-07-02", "f0a1b2c3", "Advisory fee",
                "Charged by Demo Wealth Limited for 2026-06-17 to 2026-06-30 (14 days), worked out on an average value of 11,062.50 USD", "-4.24"],
            ["", "", "Closing balance (2026-07-05)", "", "4,345.76"]
        ]);
    }

    [Test]
    public void SectionFive_IsOneLinePerSecurityLeg_WithTheQuantityHeldAfterIt()
    {
        var table = SecurityTable(Build());

        table.Columns.ShouldBe(["Date", "Ref", "Account", "Entry", "Instrument", "Quantity", "Held after", "What"]);
        table.Rows.ShouldBe(
        [
            ["2026-06-16", "77b0e2d1", "Everyday", "Buy", "AAA Alpha Limited", "10,000", "10,000",
                "10,000 AAA at 2, trade date 2026-06-16, settlement date 2026-06-18, broker reference CN-55012"],
            ["2026-06-19", "5b6c7d8e", "US shares", "Buy", "BBB Beta Inc", "50", "50",
                "50 BBB at 150, trade date 2026-06-19, settlement date 2026-06-23, broker reference CN-55013"]
        ]);
    }

    [Test]
    public void HeldAfter_StartsFromTheStoredQuantityOfTheOpeningDay()
    {
        var opening = new StatementValuation(Jun(15), 100.00m, 200.00m, 300.00m,
        [
            EverydayClosing.Lines[0] with { Quantity = 100m, LedgerQuantity = 100m }
        ]);
        var account = Everyday() with { OpeningDay = Jun(15), Opening = opening };
        var transactions = new[]
        {
            Transaction(BuyAaa, Jun(16), "Buy", [Cash(N1, "Everyday", "Principal", -200.00m, "NZD")],
                [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 100m)], execution: Execution(2.00m, "2026-06-16", "2026-06-18", null)),
            Transaction(Exchange, Jun(17), "Sell", [Cash(N1, "Everyday", "Principal", 100.00m, "NZD")],
                [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", -50m)])
        };

        var content = Build(sources: Sources(accounts: [account], transactions: transactions),
            period: new CustomerStatementBinding(CustomerId, Jun(16), Jul(5), "{}"));

        SecurityTable(content).Rows.Select(row => (row[5], row[6])).ShouldBe([("100", "200"), ("-50", "150")]);
        CashTable(content).Rows[0].ShouldBe(["", "", "Opening balance (2026-06-15)", "", "100.00"]);
    }

    [Test]
    public void AnOpeningValuationThatIsMissing_IsNotAvailable_AndSoIsTheQuantityHeldAfter()
    {
        var account = Everyday() with { OpeningDay = Jun(15), Opening = null };

        var content = Build(sources: Sources(accounts: [account], transactions: [Ledger[1]]),
            period: new CustomerStatementBinding(CustomerId, Jun(16), Jul(5), "{}"));

        CashTable(content).Rows[0].ShouldBe(["", "", "Opening balance (2026-06-15)", "", "not available"]);
        SecurityTable(content).Rows.Single()[6].ShouldBe("not available");
    }

    [Test]
    public void AnAccountWithNoEntry_SaysSo_AndSoDoesSectionFive()
    {
        var content = EverydayWith([]);

        CashTable(content).Rows.ShouldBe(
        [
            ["", "", "Opening balance", "Opened 2026-06-15", "0.00"],
            ["", "", "No entries in this period.", "", ""],
            ["", "", "Closing balance (2026-07-05)", "", "17,952.25"]
        ]);
        Texts(Section(content, 5)).ShouldBe(["No securities came in or went out in this period."]);
    }

    [Test]
    public void TheLegsOfOneTransaction_AreInTheOrderPrincipalReinvestmentFeeTax()
    {
        var dividend = Transaction(Other, Jun(20), "Dividend",
            [
                Cash(N1, "Everyday", "Tax", -33.00m, "NZD", tax: TaxDetail("Rwt", 33m, 100.00m, 33.00m, "NZD")),
                Cash(N1, "Everyday", "Reinvestment", -60.00m, "NZD"),
                Cash(N1, "Everyday", "Principal", 100.00m, "NZD")
            ],
            [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 30m)],
            dividend: new TransactionDividendDto(null, new TransactionDividendInstrumentDto(Aaa, "AAA", "Alpha Limited"), 1_000m, 0.10m, "NZD",
                "NewZealand", 0m, 30m, 2.00m, "2026-06-10", null, "2026-06-20"));

        var rows = CashTable(EverydayWith([dividend])).Rows;

        rows.Skip(1).Take(3).Select(row => (row[2], row[3], row[4])).ShouldBe(
        [
            ("Dividend", "AAA: 1,000 at 0.1 NZD per share, paid 2026-06-20", "100.00"),
            ("Dividend reinvested", "30 AAA at 2", "-60.00"),
            ("RWT", "Withheld for Inland Revenue: 33 % on 100.00 NZD", "-33.00")
        ]);
        SecurityTable(EverydayWith([dividend])).Rows.Single()[3].ShouldBe("Dividend reinvested");
    }

    /// <summary>Fund-dealing R21: the cash leg and the unit leg of a deal say the same.</summary>
    [TestCase("UnitIssue", 1, "Units issued")]
    [TestCase("UnitCancellation", -1, "Units redeemed")]
    public void ADealOfUnits_NamesTheFundThePriceAndThePricingDay_OnBothOfItsLegs(string type, int sign, string entry)
    {
        const string What = "9,245.5621 units of North Balanced Fund (NBF) at 1.0816, pricing day 2026-06-18";
        var statement = EverydayWith([
            Transaction(Other, Jun(20), type,
                [Cash(N1, "Everyday", "Principal", -sign * 10_000.00m, "NZD")],
                [Security(N1, "Everyday", Aaa, "NBF", "North Balanced Fund", sign * 9_245.5621m)],
                unitDealing: new TransactionUnitDealingDto(
                    Guid.Empty, "North Balanced Fund", Guid.Empty, "2026-06-18", 1.0816m, 9_245.5621m))
        ]);

        var (label, text, _) = FirstEntry(statement);

        (label, text).ShouldBe((entry, What));
        var row = SecurityTable(statement).Rows.Single();
        (row[3], row[^1]).ShouldBe((entry, What));
    }

    /// <summary>Fund-pricing-errors R27, R28: units at no cost have no price in the statement, and money names the fund.</summary>
    [Test]
    public void ACompensationForAPricingError_IsNoDealOfUnits()
    {
        var compensation = new TransactionPricingErrorCompensationDto(
            Guid.Empty, "North Balanced Fund", Guid.Empty, Guid.Empty, new CompensationDocumentsDto(null));
        var units = EverydayWith([
            Transaction(Other, Jun(20), "UnitIssue", [],
                [Security(N1, "Everyday", Aaa, "NBF", "North Balanced Fund", 88.7397m)],
                unitDealing: new TransactionUnitDealingDto(Guid.Empty, "North Balanced Fund", Guid.Empty, "2026-06-18", 1.0816m, 88.7397m),
                pricingErrorCompensation: compensation)
        ]);
        var money = EverydayWith([
            Transaction(Other, Jun(20), "UnitCompensation", [Cash(N1, "Everyday", "Principal", 14.65m, "NZD")],
                memo: "Pricing error compensation", pricingErrorCompensation: compensation)
        ]);

        var row = SecurityTable(units).Rows.Single();
        (row[3], row[5], row[^1]).ShouldBe(("Units issued for a pricing error", "88.7397", "88.7397 units of North Balanced Fund (NBF), at no cost"));
        FirstEntry(money).ShouldBe(("Compensation for a pricing error", "North Balanced Fund", "14.65"));
    }

    /// <summary>Fund-tax R32: units that tax moved are no deal of units.</summary>
    [TestCase("UnitCancellation", -1, "UnitsCancelled", "Units cancelled for tax")]
    [TestCase("UnitIssue", 1, "UnitsIssued", "Units issued for a tax credit")]
    public void UnitsThatTaxMoved_NameTheFundThePriceAndTheQuarter(string type, int sign, string outcome, string entry)
    {
        var statement = EverydayWith([
            Transaction(Other, Jun(20), type, [],
                [Security(N1, "Everyday", Aaa, "NBF", "North Balanced Fund", sign * 165.4511m)],
                unitDealing: new TransactionUnitDealingDto(Guid.Empty, "North Balanced Fund", null, "2026-06-18", 1.0420m, 165.4511m),
                fundTax: new TransactionFundTaxDto(
                    Guid.Empty, "North Balanced Fund", Guid.Empty, Guid.Empty, 2026, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31), outcome))
        ]);

        var row = SecurityTable(statement).Rows.Single();

        (row[3], row[^1]).ShouldBe((entry, "165.4511 units of North Balanced Fund (NBF) at 1.042, quarter to 2026-03-31"));
    }

    private static IEnumerable<TestCaseData> Entries()
    {
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Interest",
                [Cash(N1, "Everyday", "Principal", 12.34m, "NZD")],
                interest: new TransactionInterestDto { PeriodFrom = "2026-06-01", PeriodTo = "2026-06-30", Days = 30, AccruedAmount = 12.34m, GrossAmount = 12.34m }),
            "Interest", "Paid by Demo Wealth Limited for 2026-06-01 to 2026-06-30 (30 days)").SetArgDisplayNames("Interest");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Dividend",
                [Cash(N1, "Everyday", "Tax", -15.00m, "NZD", tax: TaxDetail("ForeignWithholding", 15m, 100.00m, 15.00m, "NZD"))]),
            "Foreign tax", "Withheld by the paying country: 15 % on 100.00 NZD").SetArgDisplayNames("Foreign tax");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Dividend",
                [Cash(N1, "Everyday", "Tax", -15.00m, "NZD", tax: TaxDetail("Nrwt", 15m, 100.00m, 15.00m, "NZD"))]),
            "NRWT", "Withheld for Inland Revenue: 15 % on 100.00 NZD").SetArgDisplayNames("NRWT");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Dividend", [Cash(N1, "Everyday", "Principal", 10.00m, "NZD")],
                dividend: new TransactionDividendDto(null, new TransactionDividendInstrumentDto(Aaa, "AAA", "Alpha Limited"), 100m, null, "NZD",
                    "NewZealand", 0m, null, null, null, null, null)),
            "Dividend", "AAA: 100").SetArgDisplayNames("A dividend with no amount per share and no date");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "InternalTransfer",
                [Cash(N1, "Everyday", "Principal", -10.00m, "NZD"), Cash(U1, "US shares", "Principal", 10.00m, "NZD")]),
            "Transfer", "To US shares").SetArgDisplayNames("Transfer to another account");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "InternalTransfer",
                [Cash(U1, "US shares", "Principal", -10.00m, "NZD"), Cash(N1, "Everyday", "Principal", 10.00m, "NZD")]),
            "Transfer", "From US shares").SetArgDisplayNames("Transfer from another account");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Opening", [Cash(N1, "Everyday", "Principal", 10.00m, "NZD")],
                migration: new TransactionMigrationDto("2026-06-14", "Old Platform Ltd")),
            "Opening balance", "From Old Platform Ltd, as at 2026-06-14").SetArgDisplayNames("Opening with migration");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "CloseOut", [Cash(N1, "Everyday", "Principal", -0.004m, "NZD")]),
            "Account closure", "Remainder written off when the account was closed").SetArgDisplayNames("Close-out");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Adjustment", [Cash(N1, "Everyday", "Principal", 5.00m, "NZD")], memo: "Bank fee refunded",
                adjustment: new TransactionAdjustmentDto { Reason = "ReconciliationBreak" }),
            "Adjustment", "Reconciliation: Bank fee refunded").SetArgDisplayNames("Adjustment");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Buy", [Cash(N1, "Everyday", "Principal", -10.00m, "NZD")],
                [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 5m)], memo: "Entered by hand"),
            "Buy", "5 AAA Entered by hand").SetArgDisplayNames("Buy without execution");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "TransferIn", [Cash(N1, "Everyday", "Principal", 10.00m, "NZD")], memo: "Cash from home"),
            "TransferIn", "Cash from home").SetArgDisplayNames("No row in the table: the type and the memo");
    }

    [TestCaseSource(nameof(Entries))]
    public void EachEntry_HasTheLabelAndTheTextOfTheTableEntries(TransactionDto transaction, string entry, string what)
    {
        var (label, text, _) = FirstEntry(EverydayWith([transaction]));

        (label, text).ShouldBe((entry, what));
    }

    private static IEnumerable<TestCaseData> SecurityEntries()
    {
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Split", [], [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 100m)],
                corporateAction: new TransactionCorporateActionDto
                {
                    Id = Guid.Empty, Kind = "Split", RatioNew = 2, RatioHeld = 1, ExDate = "2026-06-19", QuantityBefore = 100m, QuantityAfter = 200m
                }),
            "Split", "2 for 1, ex-date 2026-06-19").SetArgDisplayNames("Split");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "Bonus", [], [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 20m)],
                corporateAction: new TransactionCorporateActionDto
                {
                    Id = Guid.Empty, Kind = "Bonus", RatioNew = 1, RatioHeld = 5, ExDate = "2026-06-19", QuantityBefore = 100m, QuantityAfter = 120m
                }),
            "Bonus issue", "1 for 5, ex-date 2026-06-19").SetArgDisplayNames("Bonus");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "StockIn", [], [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 100m)],
                inKindTransfer: new TransactionInKindTransferDto(Guid.Empty, "In", "Other Broker Ltd", "OB-123", false, null, "2026-06-20", "CR-9")),
            "Transfer in", "From Other Broker Ltd, account OB-123, settled 2026-06-20, custodian reference CR-9").SetArgDisplayNames("Stock in");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "StockOut", [], [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", -100m)],
                inKindTransfer: new TransactionInKindTransferDto(Guid.Empty, "Out", "Other Broker Ltd", "OB-123", false, null, "2026-06-20", "CR-9")),
            "Transfer out", "To Other Broker Ltd, account OB-123, settled 2026-06-20, custodian reference CR-9").SetArgDisplayNames("Stock out");
        yield return new TestCaseData(
            Transaction(Other, Jun(20), "OpeningHoldings", [], [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 100m)],
                migration: new TransactionMigrationDto("2026-06-14", "Old Platform Ltd")),
            "Opening balance", "From Old Platform Ltd, as at 2026-06-14").SetArgDisplayNames("Opening holdings");
    }

    [TestCaseSource(nameof(SecurityEntries))]
    public void EachSecurityEntry_HasTheLabelAndTheTextOfTheTableEntries(TransactionDto transaction, string entry, string what)
    {
        var row = SecurityTable(EverydayWith([transaction])).Rows.Single();

        (row[3], row[7]).ShouldBe((entry, what));
    }

    [Test]
    public void AReversal_IsALineOnItsOwnDay_ThatNamesTheReferenceAndTheTextOfItsOriginal()
    {
        var payout = Ledger[5];
        var reversal = Transaction(Other, Jul(1), "Reversal", [Cash(N1, "Everyday", "Principal", 5_000.00m, "NZD")], original: payout.Id);

        var rows = CashTable(EverydayWith([payout, reversal], new Dictionary<Guid, TransactionDto> { [payout.Id] = payout })).Rows;

        rows[2].ShouldBe(["2026-07-01", "0a0b0c0d", "Reversal",
            "Of c2d85b3e, 2026-06-29: To J Smith, account ••••4821, reference \"WD-20481\", value date 2026-06-29", "5,000.00"]);
    }

    [Test]
    public void ALegOnAnAccountOfAnotherCustomerOrNotInTheStatement_IsNotListed()
    {
        var exchange = Ledger[2];

        var rows = CashTable(EverydayWith([exchange])).Rows;

        rows.Count.ShouldBe(3);
        rows[1][3].ShouldBe("To US shares: 9,860.00 USD at 0.58 USD per NZD");
    }
}
