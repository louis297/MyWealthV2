using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Ledger-replay R3–R5 (ADR 0022): what <c>RestateReleasedCost</c> sets and what it refuses.</summary>
public class TransactionRestateTests
{
    private const int TenantId = 1;
    private const int AccountId = 2;
    private const int InstrumentId = 11;
    private static readonly DateTimeOffset BookedAt = new(2026, 3, 10, 1, 0, 0, TimeSpan.Zero);

    [Test]
    public void ASell_TheCostOfItsLegIsSet_AndNothingElse()
    {
        var sell = Sell();
        var leg = sell.SecurityLegs.Single();
        var cash = sell.CashLegs.Select(row => (row.AccountId, row.Amount, row.Currency, row.Role)).ToList();
        var events = sell.DomainEvents.Count;

        sell.RestateReleasedCost(AccountId, InstrumentId, -4m);

        leg.CostAmount.ShouldBe(-4m);
        leg.Quantity.ShouldBe(-1m);
        leg.CostCurrency.ShouldBe("USD");
        leg.AccountId.ShouldBe(AccountId);
        leg.InstrumentId.ShouldBe(InstrumentId);
        sell.SecurityLegs.ShouldHaveSingleItem();
        sell.CashLegs.Select(row => (row.AccountId, row.Amount, row.Currency, row.Role)).ToList().ShouldBe(cash);
        sell.Type.ShouldBe(TransactionType.Sell);
        sell.BookedAt.ShouldBe(BookedAt);
        sell.ReversedByTransactionId.ShouldBeNull();
        sell.DomainEvents.Count.ShouldBe(events);
    }

    [Test]
    public void AStockOut_TheCostOfItsLegIsSet()
    {
        var stockOut = StockOut();
        var leg = stockOut.SecurityLegs.Single();

        stockOut.RestateReleasedCost(AccountId, InstrumentId, -2.5m);

        leg.CostAmount.ShouldBe(-2.5m);
        leg.Quantity.ShouldBe(-1m);
        stockOut.CashLegs.ShouldBeEmpty();
    }

    [Test]
    public void ACostOf0_IsSet()
    {
        var sell = Sell();

        sell.RestateReleasedCost(AccountId, InstrumentId, 0m);

        sell.SecurityLegs.Single().CostAmount.ShouldBe(0m);
    }

    [TestCaseSource(nameof(FactTransactions))]
    public void ATransactionThatDoesNotRelease_IsRefused(Transaction transaction)
    {
        var leg = transaction.SecurityLegs.Single();
        var cost = leg.CostAmount;

        Should.Throw<DomainException>(() => transaction.RestateReleasedCost(AccountId, InstrumentId, -1m));

        leg.CostAmount.ShouldBe(cost);
    }

    [Test]
    public void AReversedSell_IsRefused()
    {
        var sell = Sell();
        sell.Reverse(TestSources.Manual, BookedAt.AddDays(1), new Dictionary<int, decimal> { [AccountId] = 100m });

        Should.Throw<DomainException>(() => sell.RestateReleasedCost(AccountId, InstrumentId, -4m));

        sell.SecurityLegs.Single().CostAmount.ShouldBe(-3.3333m);
    }

    [TestCase(AccountId, 99)]
    [TestCase(99, InstrumentId)]
    public void AHoldingTheTransactionHasNoLegOn_IsRefused(int accountId, int instrumentId)
    {
        var sell = Sell();

        Should.Throw<DomainException>(() => sell.RestateReleasedCost(accountId, instrumentId, -4m));

        sell.SecurityLegs.Single().CostAmount.ShouldBe(-3.3333m);
    }

    [TestCase(0.0001)]
    [TestCase(4)]
    public void ACostAbove0_IsRefused(decimal cost)
    {
        var sell = Sell();

        Should.Throw<DomainException>(() => sell.RestateReleasedCost(AccountId, InstrumentId, cost));

        sell.SecurityLegs.Single().CostAmount.ShouldBe(-3.3333m);
    }

    [Test]
    public void ACostWith5DecimalPlaces_IsRefused()
    {
        var sell = Sell();

        Should.Throw<DomainException>(() => sell.RestateReleasedCost(AccountId, InstrumentId, -3.33331m));

        sell.SecurityLegs.Single().CostAmount.ShouldBe(-3.3333m);
    }

    [Test]
    public void TheStoredCost_IsRefused()
    {
        var sell = Sell();

        Should.Throw<DomainException>(() => sell.RestateReleasedCost(AccountId, InstrumentId, -3.3333m));

        sell.SecurityLegs.Single().CostAmount.ShouldBe(-3.3333m);
    }

    private static IEnumerable<TestCaseData> FactTransactions()
    {
        yield return new TestCaseData(Buy()).SetName("Buy");
        yield return new TestCaseData(StockIn()).SetName("StockIn");
        yield return new TestCaseData(Split()).SetName("Split");
        yield return new TestCaseData(Adjustment()).SetName("Adjustment");
        yield return new TestCaseData(
                Sell().Reverse(TestSources.Manual, BookedAt.AddDays(1), new Dictionary<int, decimal> { [AccountId] = 100m }))
            .SetName("Reversal");
    }

    /// <summary>A Sell of 1 of 3 held at a cost of 10: the leg stores −1 / −3.3333.</summary>
    private static Transaction Sell() =>
        Transaction.PostSell(
            tenantId: TenantId,
            accountId: AccountId,
            accountType: AccountType.Brokerage,
            accountCurrency: "USD",
            instrumentId: InstrumentId,
            quantity: 1m,
            price: Money.Create(15m, "USD"),
            fxRate: 1m,
            bookedAt: BookedAt,
            memo: null,
            reference: null,
            source: TestSources.Manual,
            currentCashSum: 0m,
            currentQuantity: 3m,
            currentCost: 10m);

    private static Transaction StockOut() =>
        Transaction.PostStockOut(
            tenantId: TenantId,
            accountId: AccountId,
            accountType: AccountType.Brokerage,
            instrumentId: InstrumentId,
            quantity: 1m,
            quoteCurrency: "USD",
            bookedAt: BookedAt,
            memo: null,
            reference: null,
            source: TestSources.Manual,
            currentQuantity: 3m,
            currentCost: 10m);

    private static Transaction Buy() =>
        Transaction.PostBuy(
            tenantId: TenantId,
            accountId: AccountId,
            accountType: AccountType.Brokerage,
            accountCurrency: "USD",
            instrumentId: InstrumentId,
            quantity: 10m,
            price: Money.Create(5m, "USD"),
            fxRate: 1m,
            bookedAt: BookedAt,
            memo: null,
            reference: null,
            source: TestSources.Manual,
            currentCashSum: 1000m);

    private static Transaction StockIn() =>
        Transaction.PostStockIn(
            tenantId: TenantId,
            accountId: AccountId,
            accountType: AccountType.Brokerage,
            instrumentId: InstrumentId,
            quantity: 100m,
            cost: 1000m,
            quoteCurrency: "USD",
            bookedAt: BookedAt,
            memo: null,
            reference: null,
            source: TestSources.Manual);

    private static Transaction Split() =>
        Transaction.PostSplit(
            tenantId: TenantId,
            accountId: AccountId,
            accountType: AccountType.Brokerage,
            type: TransactionType.Split,
            instrumentId: InstrumentId,
            newQuantity: 200m,
            quoteCurrency: "USD",
            bookedAt: BookedAt,
            memo: null,
            reference: null,
            source: TestSources.Manual,
            currentQuantity: 100m,
            currentCost: 2500m);

    private static Transaction Adjustment() =>
        Transaction.PostAdjustment(
            TenantId,
            AccountId,
            AccountType.Brokerage,
            "USD",
            AdjustmentReason.EntryError,
            "Fill price was wrong",
            null,
            BookedAt,
            TestSources.Manual,
            null,
            0m,
            new AdjustmentHoldingChange(InstrumentId, "USD", -10m, -50m, 100m, 1000m));
}
