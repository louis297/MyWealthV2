using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Portfolios;

/// <summary>Portfolio-purpose R22 to R24: <see cref="AssetMix.Of"/>.</summary>
public class AssetMixTests
{
    [Test]
    public void TheMixOfTheWorkedExample()
    {
        var mix = AssetMix.Of(
        [
            Line(15m, (AssetCategory.AustralasianEquities, 100)),
            Line(25m, (AssetCategory.InternationalEquities, 100)),
            Line(30m, (AssetCategory.NewZealandFixedInterest, 100)),
            Line(30m,
                (AssetCategory.InternationalEquities, 35),
                (AssetCategory.AustralasianEquities, 25),
                (AssetCategory.ListedProperty, 5),
                (AssetCategory.InternationalFixedInterest, 20),
                (AssetCategory.NewZealandFixedInterest, 10),
                (AssetCategory.CashAndCashEquivalents, 5))
        ]);

        mix.Shares.ShouldBe(
        [
            new AssetShare(AssetCategory.CashAndCashEquivalents, 1.5m),
            new AssetShare(AssetCategory.NewZealandFixedInterest, 33m),
            new AssetShare(AssetCategory.InternationalFixedInterest, 6m),
            new AssetShare(AssetCategory.AustralasianEquities, 22.5m),
            new AssetShare(AssetCategory.InternationalEquities, 35.5m),
            new AssetShare(AssetCategory.ListedProperty, 1.5m)
        ]);
        mix.NotCategorised.ShouldBe(0m);
        mix.GrowthShare.ShouldBe(59.5m);
        Total(mix).ShouldBe(100m);
    }

    [Test]
    public void SharesHaveFourDecimals_AndNothingIsRounded()
    {
        (AssetCategory, int)[] fund = [(AssetCategory.NewZealandFixedInterest, 35), (AssetCategory.InternationalEquities, 65)];

        var one = AssetMix.Of([Line(33.33m, fund), Line(66.67m, (AssetCategory.Commodities, 100))]);
        var all = AssetMix.Of([Line(33.33m, fund), Line(33.33m, fund), Line(33.34m, fund)]);

        one.Shares.ShouldBe(
        [
            new AssetShare(AssetCategory.NewZealandFixedInterest, 11.6655m),
            new AssetShare(AssetCategory.InternationalEquities, 21.6645m),
            new AssetShare(AssetCategory.Commodities, 66.67m)
        ]);
        one.GrowthShare.ShouldBe(21.6645m);
        Total(one).ShouldBe(100m);
        all.Shares.ShouldBe(
        [
            new AssetShare(AssetCategory.NewZealandFixedInterest, 35m),
            new AssetShare(AssetCategory.InternationalEquities, 65m)
        ]);
        Total(all).ShouldBe(100m);
    }

    [Test]
    public void ALineWithNoRow_IsNotCategorised_AndTheGrowthShareIsNotGiven()
    {
        var mix = AssetMix.Of([Line(70m, (AssetCategory.InternationalEquities, 100)), Line(20m), Line(10m)]);

        mix.Shares.ShouldBe([new AssetShare(AssetCategory.InternationalEquities, 70m)]);
        mix.NotCategorised.ShouldBe(30m);
        mix.GrowthShare.ShouldBeNull();
        Total(mix).ShouldBe(100m);
    }

    [Test]
    public void EquitiesAndProperty_AreTheGrowthAssets()
    {
        Enum.GetValues<AssetCategory>().Where(category => category.IsGrowth()).ShouldBe(
        [
            AssetCategory.AustralasianEquities,
            AssetCategory.InternationalEquities,
            AssetCategory.ListedProperty,
            AssetCategory.UnlistedProperty
        ]);
    }

    [TestCase(AssetCategory.UnlistedProperty, 100)]
    [TestCase(AssetCategory.Commodities, 0)]
    [TestCase(AssetCategory.Other, 0)]
    [TestCase(AssetCategory.CashAndCashEquivalents, 0)]
    public void APortfolioOfOneCategory(AssetCategory category, int growth)
    {
        var mix = AssetMix.Of([Line(100m, (category, 100))]);

        mix.Shares.ShouldBe([new AssetShare(category, 100m)]);
        mix.NotCategorised.ShouldBe(0m);
        mix.GrowthShare.ShouldBe(growth);
    }

    private static decimal Total(AssetMix mix) => mix.Shares.Sum(row => row.Share) + mix.NotCategorised;

    private static (decimal, IReadOnlyList<InstrumentAssetCategory>) Line(
        decimal weight, params (AssetCategory Category, int Percent)[] rows)
    {
        var instrument = Instrument.Create(1, "BAL", "Balanced Fund", Currency.Create("NZD", "New Zealand Dollar", 2));
        instrument.SetAssetCategories(
            rows.Select(row => new AssetCategoryInput(row.Category, row.Percent)).ToList(),
            rows.Length > 0 ? "A note." : null);
        return (weight, instrument.AssetCategories);
    }
}
