using MyWealthV2.Application.NetWorth;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.NetWorth;

/// <summary>The order and the limit of <c>topHoldings</c> (net-worth-breakdown-fold R10, R11).</summary>
public class TopHoldingsRankTests
{
    [Test]
    public void Example1_RanksByTheValueInTheReportingCurrency_AndTheHoldingThatIsNotFoldedComesLast()
    {
        var ranked = TopHoldingsRank.Rank([
            Item("JJJ", "JPY", 1_200_000m, "StaleRate", null),
            Item("AAA", "NZD", 1_200.00m, "Folded", 1_200.00m),
            Item("UUU", "USD", 800.00m, "Folded", 1_385.60m),
            Item("NNN", "USD", 0m, "Folded", 0.00m)
        ]);

        ranked.Select(item => item.Symbol).ShouldBe(["UUU", "AAA", "NNN", "JJJ"]);
    }

    [Test]
    public void FoldedItemsOfTheSameValue_AreOrderedBySymbol_ThenByInstrumentId()
    {
        var first = new Guid("00000000-0000-0000-0000-000000000001");
        var second = new Guid("00000000-0000-0000-0000-000000000002");

        var ranked = TopHoldingsRank.Rank([
            Item("BBB", "NZD", 50m, "Folded", 50m),
            Item("AAA", "NZD", 50m, "Folded", 50m, second),
            Item("AAA", "NZD", 50m, "Folded", 50m, first),
            Item("CCC", "NZD", 60m, "Folded", 60m)
        ]);

        ranked.Select(item => (item.Symbol, item.InstrumentId)).ShouldBe([
            ("CCC", ranked[0].InstrumentId), ("AAA", first), ("AAA", second), ("BBB", ranked[3].InstrumentId)
        ]);
    }

    [Test]
    public void AHoldingThatIsNotFolded_ComesAfterAFoldedHoldingOfValueZero()
    {
        var ranked = TopHoldingsRank.Rank([
            Item("BIG", "GBP", 9_000_000m, "NoRate", null),
            Item("NIL", "USD", 0m, "Folded", 0m)
        ]);

        ranked.Select(item => item.Symbol).ShouldBe(["NIL", "BIG"]);
    }

    [Test]
    public void HoldingsThatAreNotFolded_AreOrderedByCurrency_ThenMarketValueDescending_ThenSymbol()
    {
        var ranked = TopHoldingsRank.Rank([
            Item("G1", "GBP", 5m, "NoRate", null),
            Item("A1", "AUD", 1m, "StaleRate", null),
            Item("A2", "AUD", 9m, "StaleRate", null),
            Item("A0", "AUD", 9m, "StaleRate", null)
        ]);

        ranked.Select(item => item.Symbol).ShouldBe(["A0", "A2", "A1", "G1"]);
    }

    [Test]
    public void TwelveItems_GiveTheFirstTenOfTheOrder()
    {
        var items = Enumerable.Range(1, 12)
            .Select(index => Item($"S{index:00}", "NZD", index, "Folded", index))
            .ToList();

        var ranked = TopHoldingsRank.Rank(items);

        TopHoldingsRank.Limit.ShouldBe(10);
        ranked.Select(item => item.Symbol).ShouldBe(
            ["S12", "S11", "S10", "S09", "S08", "S07", "S06", "S05", "S04", "S03"]);
    }

    [Test]
    public void TenItems_GiveTheTenInOrder_AndNoneGiveNone()
    {
        TopHoldingsRank.Rank(Enumerable.Range(1, 10).Select(index => Item($"S{index:00}", "NZD", index, "Folded", index)))
            .Select(item => item.Symbol)
            .ShouldBe(["S10", "S09", "S08", "S07", "S06", "S05", "S04", "S03", "S02", "S01"]);
        TopHoldingsRank.Rank([]).ShouldBeEmpty();
    }

    [Test]
    public void TenFoldedItemsAndTwoThatAreNot_HoldOnlyTheFoldedOnes()
    {
        var items = Enumerable.Range(1, 10)
            .Select(index => Item($"F{index:00}", "NZD", index, "Folded", index))
            .Append(Item("X1", "JPY", 1_000_000m, "NoRate", null))
            .Append(Item("X2", "GBP", 1_000m, "StaleRate", null))
            .ToList();

        var ranked = TopHoldingsRank.Rank(items);

        ranked.Count.ShouldBe(10);
        ranked.ShouldAllBe(item => item.Folded.Status == "Folded");
    }

    private static NetWorthTopHoldingDto Item(
        string symbol, string currency, decimal marketValue, string status, decimal? value, Guid? instrumentId = null) => new()
    {
        InstrumentId = instrumentId ?? Guid.NewGuid(),
        Symbol = symbol,
        Quantity = 1m,
        MarketValue = marketValue,
        Currency = currency,
        Folded = new HoldingFoldDto(status, null, value)
    };
}
