using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerStatement;

/// <summary>
/// The worked example of customer-statement §1.1: the Customer of customer-performance §1.1, the statement of 15 June to
/// 5 July 2026, read at 01:15 UTC on 8 July 2026. The Transactions T1 to T8 carry the details the transaction item gives.
/// </summary>
internal static class StatementFixture
{
    public static readonly DateTimeOffset GeneratedAt = new(2026, 7, 8, 1, 15, 0, TimeSpan.Zero);

    public static readonly Guid CustomerId = Guid.Parse("00000000-0000-0000-0000-0000000000c1");

    public static readonly Guid Aaa = Guid.Parse("00000000-0000-0000-0000-0000000000aa");
    public static readonly Guid Bbb = Guid.Parse("00000000-0000-0000-0000-0000000000bb");

    // Transactions with ids whose first 8 characters differ, so each has its own reference (R23).
    public static readonly Guid Deposit = Guid.Parse("3f9a12c4-1111-4111-8111-111111111111");
    public static readonly Guid BuyAaa = Guid.Parse("77b0e2d1-2222-4222-8222-222222222222");
    public static readonly Guid Exchange = Guid.Parse("a41c9e07-3333-4333-8333-333333333333");
    public static readonly Guid BuyBbb = Guid.Parse("5b6c7d8e-4444-4444-8444-444444444444");
    public static readonly Guid UsdDeposit = Guid.Parse("6c7d8e9f-5555-4555-8555-555555555555");
    public static readonly Guid Payout = Guid.Parse("c2d85b3e-6666-4666-8666-666666666666");
    public static readonly Guid NzdFee = Guid.Parse("e90f3a66-7777-4777-8777-777777777777");
    public static readonly Guid UsdFee = Guid.Parse("f0a1b2c3-8888-4888-8888-888888888888");

    public static CustomerStatementBinding Period => new(CustomerId, Jun(15), Jul(5), "{}");

    public static FirmDetails Firm => new("Demo Wealth Limited", "1 Example Street\nWellington 6011", "Questions: statements@demo.example", null);

    public static CustomerStatementSources Sources(
        FirmDetails? firm = null,
        IReadOnlyList<StatementAccount>? accounts = null,
        IReadOnlyList<TransactionDto>? transactions = null,
        IReadOnlyDictionary<Guid, TransactionDto>? originals = null,
        IReadOnlyList<string>? external = null,
        IReadOnlyDictionary<string, string>? custodians = null) =>
        new(
            "North Advisory",
            firm ?? Firm,
            "Ned North",
            accounts ?? [Everyday(), UsShares()],
            external ?? ["Old broker"],
            transactions ?? Ledger,
            originals ?? new Dictionary<Guid, TransactionDto>(),
            custodians ?? new Dictionary<string, string> { ["NZD"] = "Example Custody Limited", ["USD"] = "Example Custody Limited" },
            new Dictionary<string, int> { ["NZD"] = 2, ["USD"] = 2 });

    public static StatementAccount Everyday(StatementValuation? closing = null) =>
        new(N1, "Everyday", "NZD", Jun(15), null, null, Jul(5), closing ?? EverydayClosing, null);

    public static StatementAccount UsShares(StatementValuation? closing = null) =>
        new(U1, "US shares", "USD", Jun(17), null, null, Jul(5), closing ?? UsSharesClosing, null);

    public static StatementValuation EverydayClosing => new(Jul(5), 17_952.25m, 20_900.00m, 38_852.25m,
    [
        new StatementHolding(Aaa, "AAA", "Alpha Limited", 10_000m, 10_000m, ValuationLineStatus.Valued, 2.09m, "NZD", Jul(3), 20_900.00m,
            20_900.00m, ValuationCostStatus.Known, 20_030.00m, "NZD", 870.00m)
    ]);

    public static StatementValuation UsSharesClosing => new(Jul(5), 4_345.76m, 7_800.00m, 12_145.76m,
    [
        new StatementHolding(Bbb, "BBB", "Beta Inc", 50m, 50m, ValuationLineStatus.Valued, 156.00m, "USD", Jul(3), 7_800.00m,
            7_800.00m, ValuationCostStatus.Known, 7_510.00m, "USD", 290.00m)
    ]);

    public static IReadOnlyList<TransactionDto> Ledger =>
    [
        Transaction(Deposit, Jun(15), "TransferIn", [Cash(N1, "Everyday", "Principal", 60_000.00m, "NZD")],
            bankReceipt: new TransactionBankReceiptDto
            {
                ValueDate = "2026-06-15", Reference = "SMITH J 10482", PayerName = "J Smith", PayerAccount = "••••4821"
            }),
        Transaction(BuyAaa, Jun(16), "Buy",
            [
                Cash(N1, "Everyday", "Principal", -20_000.00m, "NZD"),
                Cash(N1, "Everyday", "Fee", -30.00m, "NZD", fee: Fee("Brokerage", 20_000.00m, 30.00m, "NZD"))
            ],
            [Security(N1, "Everyday", Aaa, "AAA", "Alpha Limited", 10_000m)],
            execution: Execution(2.00m, "2026-06-16", "2026-06-18", "CN-55012")),
        Transaction(Exchange, Jun(18), "FxConversion",
            [Cash(N1, "Everyday", "Principal", -17_000.00m, "NZD"), Cash(U1, "US shares", "Principal", 9_860.00m, "USD")],
            fx: new TransactionFxDto { BaseCurrency = "NZD", QuoteCurrency = "USD", Rate = 0.58m, RateAsOfDate = "2026-06-18" }),
        Transaction(BuyBbb, Jun(19), "Buy",
            [
                Cash(U1, "US shares", "Principal", -7_500.00m, "USD"),
                Cash(U1, "US shares", "Fee", -10.00m, "USD", fee: Fee("Brokerage", 7_500.00m, 10.00m, "USD"))
            ],
            [Security(U1, "US shares", Bbb, "BBB", "Beta Inc", 50m)],
            execution: Execution(150.00m, "2026-06-19", "2026-06-23", "CN-55013")),
        Transaction(UsdDeposit, Jun(22), "TransferIn", [Cash(U1, "US shares", "Principal", 2_000.00m, "USD")],
            bankReceipt: new TransactionBankReceiptDto { ValueDate = "2026-06-22", Reference = "SMITH J USD", PayerName = "J Smith" }),
        Transaction(Payout, Jun(29), "TransferOut", [Cash(N1, "Everyday", "Principal", -5_000.00m, "NZD")],
            payment: new TransactionPaymentDto
            {
                ValueDate = "2026-06-29", Reference = "WD-20481", PayeeName = "J Smith", PayeeAccount = "••••4821"
            }),
        Transaction(NzdFee, Jul(2), "Fee", [Cash(N1, "Everyday", "Fee", -17.75m, "NZD", fee: Fee("Advisory", 45_865.63m, 17.75m, "NZD"))],
            advisoryFee: AdvisoryFee("2026-06-15", "2026-06-30", 16, 17.75m)),
        Transaction(UsdFee, Jul(2), "Fee", [Cash(U1, "US shares", "Fee", -4.24m, "USD", fee: Fee("Advisory", 11_062.50m, 4.24m, "USD"))],
            advisoryFee: AdvisoryFee("2026-06-17", "2026-06-30", 14, 4.24m))
    ];

    public static CustomerStatementContent Build(
        CustomerPerformanceRead? read = null,
        CustomerStatementSources? sources = null,
        CustomerStatementBinding? period = null) =>
        CustomerStatementReport.Build(read ?? PerformanceReportFixture.Example, sources ?? Sources(), period ?? Period, GeneratedAt, GeneratedAt);

    public static StatementSection Section(CustomerStatementContent content, int number) =>
        content.Sections.Single(section => section.Title.StartsWith($"{number}. ", StringComparison.Ordinal));

    public static IReadOnlyList<string> Texts(StatementSection section) =>
        section.Blocks.OfType<StatementText>().Select(text => text.Text).ToList();

    public static IReadOnlyList<StatementTable> Tables(StatementSection section) => section.Blocks.OfType<StatementTable>().ToList();

    public static TransactionDto Transaction(
        Guid id,
        DateOnly day,
        string type,
        IReadOnlyList<TransactionCashDto> cash,
        IReadOnlyList<TransactionSecurityDto>? security = null,
        int hour = 10,
        string? memo = null,
        Guid? original = null,
        TransactionBankReceiptDto? bankReceipt = null,
        TransactionPaymentDto? payment = null,
        TransactionExecutionDto? execution = null,
        TransactionFxDto? fx = null,
        TransactionAdvisoryFeeDto? advisoryFee = null,
        TransactionInterestDto? interest = null,
        TransactionDividendDto? dividend = null,
        TransactionCorporateActionDto? corporateAction = null,
        TransactionInKindTransferDto? inKindTransfer = null,
        TransactionMigrationDto? migration = null,
        TransactionAdjustmentDto? adjustment = null,
        TransactionUnitDealingDto? unitDealing = null,
        TransactionPricingErrorCompensationDto? pricingErrorCompensation = null,
        TransactionFundTaxDto? fundTax = null) =>
        new()
        {
            Id = id,
            TenantId = Guid.Empty,
            Type = type,
            Cash = cash,
            Security = security ?? [],
            BookedAt = new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero),
            Memo = memo,
            OriginalTransactionId = original,
            RowVersion = "",
            BankReceipt = bankReceipt,
            Payment = payment,
            Execution = execution,
            Fx = fx,
            AdvisoryFee = advisoryFee,
            Interest = interest,
            Dividend = dividend,
            CorporateAction = corporateAction,
            InKindTransfer = inKindTransfer,
            Migration = migration,
            Adjustment = adjustment,
            UnitDealing = unitDealing,
            PricingErrorCompensation = pricingErrorCompensation,
            FundTax = fundTax
        };

    public static TransactionCashDto Cash(
        Guid account, string name, string role, decimal amount, string currency, TransactionFeeDto? fee = null, TransactionTaxDto? tax = null) =>
        new()
        {
            AccountId = account,
            AccountName = name,
            CustomerId = CustomerId,
            CustomerName = "Ned North",
            Role = role,
            Amount = amount,
            Currency = currency,
            Fee = fee,
            Tax = tax
        };

    public static TransactionSecurityDto Security(Guid account, string name, Guid instrument, string symbol, string instrumentName, decimal quantity) =>
        new()
        {
            AccountId = account,
            AccountName = name,
            CustomerId = CustomerId,
            CustomerName = "Ned North",
            InstrumentId = instrument,
            Symbol = symbol,
            InstrumentName = instrumentName,
            Quantity = quantity,
            Cost = 0m,
            CostCurrency = "NZD"
        };

    public static TransactionFeeDto Fee(string kind, decimal basis, decimal amount, string currency) =>
        new() { Kind = kind, BasisAmount = basis, Amount = amount, Currency = currency };

    public static TransactionTaxDto TaxDetail(string kind, decimal rate, decimal basis, decimal amount, string currency) =>
        new() { Kind = kind, RatePercent = rate, BasisAmount = basis, Amount = amount, Currency = currency };

    public static TransactionExecutionDto Execution(decimal price, string tradeDate, string settlementDate, string? brokerReference) =>
        new()
        {
            OrderId = Guid.Empty, FillId = Guid.Empty, Price = price, TradeDate = tradeDate, SettlementDate = settlementDate,
            BrokerReference = brokerReference
        };

    public static TransactionAdvisoryFeeDto AdvisoryFee(string from, string to, int days, decimal amount) =>
        new() { ChargeId = Guid.Empty, PeriodFrom = from, PeriodTo = to, Days = days, ChargeAmount = amount };
}
