using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundAssetFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R25 (docs/features/fund-update.md): the largest assets of a fund.</summary>
public class FundTopAssetsTests
{
    /// <summary>§1.1: seven assets that come to more than the net asset value, since the fund owes something.</summary>
    [Test]
    public void TheSevenAssetsOfTheExample()
    {
        var top = FundTopAssets.Of(Example(), NetAssetValue);

        top.TotalPercent.ShouldBe(100.01m);
        top.Items.Select(item => (item.Name, item.Instrument?.Symbol, item.Instrument?.Country, item.Type, item.Value, item.PercentOfNetAssetValue)).ShouldBe(
        [
            ("Koru Holdings", "KORU", "NZ", FundAssetType.AustralasianEquities, 396_000.00m, 47.22m),
            ("Acme Corporation", "ACME.SIM", "US", FundAssetType.InternationalEquities, 159_360.00m, 19.00m),
            ("Cash (NZD)", null, null, FundAssetType.CashAndCashEquivalents, 109_800.00m, 13.09m),
            ("Haven Property", "HAVEN", "NZ", FundAssetType.ListedProperty, 84_000.00m, 10.02m),
            ("World Fund", "WORLD.SIM", "US", FundAssetType.DiversifiedFund, 66_400.00m, 7.92m),
            ("Newco", "NEWCO.SIM", null, FundAssetType.Unknown, 16_600.00m, 1.98m),
            ("Cash (USD)", null, null, FundAssetType.CashAndCashEquivalents, 6_640.00m, 0.79m)
        ]);
    }

    /// <summary>R25: one asset over every account that holds it.</summary>
    [Test]
    public void AnInstrumentInTwoAccounts_IsOneAsset()
    {
        var top = FundTopAssets.Of(
            Assets([new FundAccountValue("NZD", 1m, 10m, [new(Koru.Id, 50m)]), new FundAccountValue("USD", 2m, 5m, [new(Koru.Id, 20m)])], [], Koru), 200m);

        top.Items.Select(item => (item.Name, item.Value, item.PercentOfNetAssetValue)).ShouldBe(
            [("Koru Holdings", 90m, 45.00m), ("Cash (NZD)", 10m, 5.00m), ("Cash (USD)", 10m, 5.00m)]);
    }

    /// <summary>R25: ten of twelve, the highest first; two of the same value are by name.</summary>
    [Test]
    public void TheTenLargest_AreListed()
    {
        var instruments = Enumerable.Range(1, 12).Select(id => Instrument(id, $"S{id}", $"Share {id:00}", "NZ", (AssetCategory.AustralasianEquities, 100))).ToArray();
        var holdings = instruments.Select(instrument => new FundHoldingValue(instrument.Id, instrument.Id is 7 or 8 ? 700m : instrument.Id * 100m)).ToList();

        var top = FundTopAssets.Of(Assets([new FundAccountValue("NZD", 1m, 0m, holdings)], [], instruments), 10_000m);

        top.Items.Select(item => item.Name).ShouldBe(
            ["Share 12", "Share 11", "Share 10", "Share 09", "Share 07", "Share 08", "Share 06", "Share 05", "Share 04", "Share 03"]);
        top.TotalPercent.ShouldBe(74.00m);
    }

    [Test]
    public void AnAssetOf0OrBelow_IsNotListed()
    {
        var top = FundTopAssets.Of(Assets([new FundAccountValue("NZD", 1m, -5m, [new(Koru.Id, 0m), new(Haven.Id, 10m)])], [3m], Koru, Haven), 8m);

        top.Items.Select(item => (item.Name, item.PercentOfNetAssetValue)).ShouldBe([("Haven Property", 125.00m)]);
        top.TotalPercent.ShouldBe(125.00m);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void ANetAssetValueOf0OrBelow_HasNoShare(int netAssetValue)
    {
        var top = FundTopAssets.Of(Example(), netAssetValue);

        top.TotalPercent.ShouldBeNull();
        top.Items.Count.ShouldBe(7);
        top.Items.ShouldAllBe(item => item.PercentOfNetAssetValue == null);
    }
}
