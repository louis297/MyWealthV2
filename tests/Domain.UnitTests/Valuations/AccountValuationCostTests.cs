using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Valuations.WorkedExample;

namespace MyWealthV2.Domain.UnitTests.Valuations;

/// <summary>Cost-on-a-past-day R9–R16: the cost of the day, the average cost and the unrealised gain of a line.</summary>
public class AccountValuationCostTests
{
    private const int Instrument = 7;

    private static readonly DateOnly Wednesday = new(2026, 3, 25);

    [Test]
    public void AKnownCost_GivesTheCostTheAverageAndTheGain_InTheQuoteCurrency()
    {
        var valuation = Value(260m, Known(1768m), Price(8.00m), Rate(1.5m));

        var line = valuation.Lines.Single();
        (line.Status, line.MarketValue, line.Value).ShouldBe((ValuationLineStatus.Valued, (decimal?)2080.00m, (decimal?)3120.00m));
        (line.CostStatus, line.Cost, line.CostCurrency, line.AverageCost, line.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.Known, (decimal?)1768m, "USD", (decimal?)6.80m, (decimal?)312.00m));
    }

    [Test]
    public void TheAverage_IsRoundedTo8Places()
    {
        var line = Value(3m, Known(1000m), Price(400m), Rate(1.5m)).Lines.Single();

        line.AverageCost.ShouldBe(333.33333333m);
        line.UnrealisedGain.ShouldBe(200.00m);
    }

    [Test]
    public void OnADayTheExDateRuleRestates_TheAverageIsOnTheRestatedQuantity()
    {
        var split = new BasisChange(Instrument, Wednesday, LedgerDay.End(Wednesday).AddHours(12), CorporateActionKind.Split, 2, 1);
        var position = new AccountPosition(Wednesday, 0m, [new PositionLine(Instrument, 100m, Known(1000m))]);

        var line = AccountValuation.Compute(
            position, "NZD", DecimalPlaces, Prices(Price(6.00m)), Rates(Rate(1.5m)), [split]).Lines.Single();

        (line.Quantity, line.LedgerQuantity).ShouldBe((200m, 100m));
        (line.Cost, line.AverageCost, line.UnrealisedGain).ShouldBe(((decimal?)1000m, (decimal?)5.00m, (decimal?)200.00m));
    }

    [Test]
    public void ANoRateLine_HasItsGain()
    {
        var line = Value(260m, Known(1768m), Price(8.00m), rate: null).Lines.Single();

        line.Status.ShouldBe(ValuationLineStatus.NoRate);
        (line.CostStatus, line.Cost, line.AverageCost, line.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.Known, (decimal?)1768m, (decimal?)6.80m, (decimal?)312.00m));
    }

    [Test]
    public void AStaleRateLine_HasItsGain()
    {
        var line = Value(260m, Known(1768m), Price(8.00m), new StoredRate(1.5m, Wednesday.AddDays(-5), "Frankfurter")).Lines.Single();

        line.Status.ShouldBe(ValuationLineStatus.StaleRate);
        line.UnrealisedGain.ShouldBe(312.00m);
    }

    [Test]
    public void ANoPriceLine_HasItsCostAndAverage_AndNoGain()
    {
        var line = Value(260m, Known(1768m), price: null, Rate(1.5m)).Lines.Single();

        line.Status.ShouldBe(ValuationLineStatus.NoPrice);
        (line.CostStatus, line.Cost, line.CostCurrency, line.AverageCost, line.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.Known, (decimal?)1768m, "USD", (decimal?)6.80m, (decimal?)null));
    }

    [Test]
    public void AStalePriceLine_HasItsCostAndAverage_AndNoGain()
    {
        var line = Value(260m, Known(1768m), new StoredPrice(8.00m, "USD", Wednesday.AddDays(-5), "EODHD"), Rate(1.5m)).Lines.Single();

        line.Status.ShouldBe(ValuationLineStatus.StalePrice);
        (line.Cost, line.AverageCost, line.UnrealisedGain).ShouldBe(((decimal?)1768m, (decimal?)6.80m, (decimal?)null));
    }

    [Test]
    public void APriceBeforeACorporateActionLine_HasItsCostAndAverage_AndNoGain()
    {
        var split = new BasisChange(Instrument, Wednesday, LedgerDay.End(Wednesday).AddHours(-6), CorporateActionKind.Split, 2, 1);
        var position = new AccountPosition(Wednesday, 0m, [new PositionLine(Instrument, 200m, Known(1000m))]);

        var line = AccountValuation.Compute(
            position, "NZD", DecimalPlaces, Prices(new StoredPrice(10.00m, "USD", Wednesday.AddDays(-1), "EODHD")),
            Rates(Rate(1.5m)), [split]).Lines.Single();

        line.Status.ShouldBe(ValuationLineStatus.PriceBeforeCorporateAction);
        (line.Cost, line.AverageCost, line.UnrealisedGain).ShouldBe(((decimal?)1000m, (decimal?)5.00m, (decimal?)null));
    }

    [Test]
    public void ALoss_IsNegative()
    {
        var line = Value(100m, Known(1500m), Price(12.00m), Rate(1.5m)).Lines.Single();

        line.UnrealisedGain.ShouldBe(-300.00m);
    }

    [Test]
    public void AWalkFault_GivesNoCostFigure_AndChangesNeitherTheStatusNorComplete()
    {
        var valuation = Value(30m, new PositionCost(null, "USD"), Price(11.00m), Rate(1.5m));

        var line = valuation.Lines.Single();
        (line.Status, line.Value).ShouldBe((ValuationLineStatus.Valued, (decimal?)495.00m));
        (line.CostStatus, line.Cost, line.CostCurrency, line.AverageCost, line.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.WalkFault, (decimal?)null, (string?)null, (decimal?)null, (decimal?)null));
        (valuation.Complete, valuation.UnvaluedCount, valuation.Total).ShouldBe((true, 0, 595.00m));
    }

    [Test]
    public void ANegativeQuantity_HasAWalkFault()
    {
        var line = Value(-20m, new PositionCost(null, "USD"), Price(11.00m), Rate(1.5m)).Lines.Single();

        (line.Status, line.CostStatus, line.Cost).ShouldBe((ValuationLineStatus.NegativeQuantity, ValuationCostStatus.WalkFault, (decimal?)null));
    }

    [Test]
    public void ALineWithoutAPositionCost_IsNotRecorded()
    {
        var line = Value(260m, cost: null, Price(8.00m), Rate(1.5m)).Lines.Single();

        (line.CostStatus, line.Cost, line.CostCurrency, line.AverageCost, line.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.NotRecorded, (decimal?)null, (string?)null, (decimal?)null, (decimal?)null));
    }

    [Test]
    public void ACostOf0_IsKnown()
    {
        var line = Value(50m, Known(0m), Price(4.00m), Rate(1.5m)).Lines.Single();

        (line.CostStatus, line.Cost, line.AverageCost, line.UnrealisedGain)
            .ShouldBe((ValuationCostStatus.Known, (decimal?)0m, (decimal?)0m, (decimal?)200.00m));
    }

    [Test]
    public void TheCostCurrency_IsTheQuoteCurrency_InTheAccountCurrencyToo()
    {
        var position = new AccountPosition(Wednesday, 0m, [new PositionLine(Instrument, 10m, new PositionCost(90m, "nzd "))]);

        var line = AccountValuation.Compute(
            position, "NZD", DecimalPlaces, Prices(new StoredPrice(10.00m, "NZD", Wednesday, "EODHD")),
            new Dictionary<string, StoredRate>(), []).Lines.Single();

        (line.CostCurrency, line.UnrealisedGain, line.Value).ShouldBe(("NZD", (decimal?)10.00m, (decimal?)100.00m));
    }

    private static PositionCost Known(decimal amount) => new(amount, "USD");

    private static StoredPrice Price(decimal amount) => new(amount, "USD", Wednesday, "EODHD");

    private static StoredRate Rate(decimal rate) => new(rate, Wednesday, "Frankfurter");

    private static Dictionary<int, StoredPrice> Prices(StoredPrice? price) =>
        price is null ? [] : new Dictionary<int, StoredPrice> { [Instrument] = price };

    private static Dictionary<string, StoredRate> Rates(StoredRate? rate) =>
        rate is null ? [] : new Dictionary<string, StoredRate> { ["USD"] = rate };

    /// <summary>One USD line on an NZD account holding cash 100.</summary>
    private static AccountValuation Value(decimal quantity, PositionCost? cost, StoredPrice? price, StoredRate? rate) =>
        AccountValuation.Compute(
            new AccountPosition(Wednesday, 100m, [new PositionLine(Instrument, quantity, cost)]),
            "NZD", DecimalPlaces, Prices(price), Rates(rate), []);
}
