using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.ManagedFunds.FundAssetCategory;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundAssetFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R23 (docs/features/fund-update.md): what a fund held, by asset category.</summary>
public class FundAssetMixTests
{
    private static (FundAssetCategory, decimal, decimal?)[] Rows(FundAssetMix mix) =>
        [.. mix.Categories.Select(row => (row.Category, row.Value, row.Percent))];

    /// <summary>§1.1: the shares add up to 100.01.</summary>
    [Test]
    public void TheMixOfTheExample()
    {
        var mix = FundAssetMix.Of(Example());

        (mix.Total, mix.Complete).ShouldBe((840_102.36m, true));
        Rows(mix).ShouldBe(
        [
            (CashAndCashEquivalents, 116_440.00m, 13.86m), (InternationalFixedInterest, 26_560.00m, 3.16m), (AustralasianEquities, 396_000.00m, 47.14m),
            (InternationalEquities, 199_200.00m, 23.71m), (ListedProperty, 84_000.00m, 10.00m), (Other, 1_302.36m, 0.16m), (Unknown, 16_600.00m, 1.98m)
        ]);
        mix.Uncategorised.ShouldBe(["Newco"]);
        mix.OtherNotes.ShouldBeEmpty();
        mix.HasAmountOwed.ShouldBeTrue();
    }

    /// <summary>R23: a third of 100.01 is 33.00, and what is left goes to the last row.</summary>
    [Test]
    public void TheLastRow_TakesWhatTheOthersLeave()
    {
        var spread = Instrument(9, "MIX", "Mixed", "NZ", (AssetCategory.Other, 34), (AssetCategory.Commodities, 33), (AssetCategory.ListedProperty, 33));

        var mix = FundAssetMix.Of(Assets([new FundAccountValue("NZD", 1m, 0m, [new(9, 100.01m)])], [], spread));

        Rows(mix).Select(row => (row.Item1, row.Item2)).ShouldBe([(ListedProperty, 33.00m), (Commodities, 33.00m), (Other, 34.01m)]);
        mix.Total.ShouldBe(100.01m);
        mix.OtherNotes.ShouldBe([GoldNote]);
        mix.HasAmountOwed.ShouldBeFalse();
    }

    /// <summary>R23: an overdrawn account counts below 0, and a category that comes to 0 is left out.</summary>
    [Test]
    public void NegativeCash_CountsAsItIs()
    {
        var mix = FundAssetMix.Of(Assets(
            [new FundAccountValue("NZD", 1m, -200m, [new(Koru.Id, 1_000m)]), new FundAccountValue("USD", 1.6600m, 0m, [new(Newco.Id, 0m)])], [], Koru, Newco));

        Rows(mix).ShouldBe([(CashAndCashEquivalents, -200m, -25.00m), (AustralasianEquities, 1_000m, 125.00m)]);
        mix.Uncategorised.ShouldBeEmpty();
    }

    [Test]
    public void ATotalOf0OrBelow_HasNoShare()
    {
        var mix = FundAssetMix.Of(Assets([new FundAccountValue("NZD", 1m, -5m, [])], []));

        (mix.Total, mix.Categories.ShouldHaveSingleItem()).ShouldBe((-5m, new FundCategoryValue(CashAndCashEquivalents, -5m, null)));
        FundAssetMix.Of(Assets([], [])).Categories.ShouldBeEmpty();
    }

    [Test]
    public void AValuationThatLeftSomethingOut_IsSaid() => FundAssetMix.Of(Example() with { Complete = false }).Complete.ShouldBeFalse();
}
