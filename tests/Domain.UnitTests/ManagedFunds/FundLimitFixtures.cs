using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>The ranges, the holdings and the investors of docs/features/fund-limits.md §1.1.</summary>
internal static class FundLimitFixtures
{
    public const int RunId = 21;
    public const decimal NetAssetValue = 871_159.75m;
    public static readonly DateOnly FirstDay = new(2028, 5, 8);
    public static readonly DateTimeOffset At = new(2028, 5, 10, 2, 31, 7, TimeSpan.Zero);
    public static readonly ManagedFund Fund = DealingFixtures.Fund();

    /// <summary>The six ranges from 2028-04-17.</summary>
    public static FundTargetInvestmentMix Target() => Target(
        new(AssetCategory.CashAndCashEquivalents, 10, 5, 20), new(AssetCategory.InternationalFixedInterest, 5, 0, 10),
        new(AssetCategory.AustralasianEquities, 45, 35, 50), new(AssetCategory.InternationalEquities, 30, 20, 40), new(AssetCategory.ListedProperty, 10, 5, 15),
        new(AssetCategory.Other, 0, 0, 2));

    public static FundTargetInvestmentMix Target(params TargetMixRowInput[] rows)
    {
        var mix = FundTargetInvestmentMix.First(Fund, rows, 41, At);
        mix.Id = 61;
        return mix;
    }

    /// <summary>The holdings of 2028-05-08, with KORU at <paramref name="koru"/> and NZD cash of <paramref name="cash"/>.</summary>
    public static FundAssetMix Mix(decimal koru = 438_000m, decimal cash = 100_000m)
    {
        var newco = FundAssetFixtures.Instrument(5, "NEWCO.SIM", "Newco", null, (AssetCategory.InternationalEquities, 100));
        return FundAssetMix.Of(FundAssetFixtures.Assets(
            [
                new FundAccountValue("NZD", 1m, cash, [new(FundAssetFixtures.Koru.Id, koru), new(FundAssetFixtures.Haven.Id, 84_500m)]),
                new FundAccountValue(
                    "USD", 1.6500m, 4_000m, [new(FundAssetFixtures.Acme.Id, 97_000m), new(FundAssetFixtures.World.Id, 40_400m), new(newco.Id, 10_200m)])
            ],
            [], FundAssetFixtures.Koru, FundAssetFixtures.Haven, FundAssetFixtures.Acme, FundAssetFixtures.World, newco));
    }

    public static FundAssetMix EmptyMix() => FundAssetMix.Of(FundAssetFixtures.Assets([], []));

    /// <summary>The fund valuation of <paramref name="day"/>; one that is not complete has an account with no rate.</summary>
    public static FundValuation Valuation(DateOnly day, bool complete = true) => FundValuation.From(
        Fund, day,
        [
            FundValuationLine.ForAccount(
                StoredValuation.From(DealingFixtures.TenantId, 12, new AccountValuation(day, "NZD", 872_640m, [], 0m, 872_640m, true, 0), RunId, At),
                complete ? new FundLineFold(FundValuationLineStatus.Counted, null, 872_640m) : new FundLineFold(FundValuationLineStatus.NoRate, null, null))
        ],
        RunId, At);

    /// <summary>Investors with these units, each a Customer with one Account.</summary>
    public static FundInvestorCount Investors(params decimal[] units) => FundInvestorCount.Of(
        units.Select((value, index) => (Account: index + 1, value)).ToDictionary(row => row.Account, row => row.value),
        Enumerable.Range(1, units.Length).ToDictionary(account => account, account => 100 + account));

    /// <summary>25 investors with the same units.</summary>
    public static FundInvestorCount Many() => Investors([.. Enumerable.Repeat(100m, 25)]);

    public static FundLimitCheck Check(
        DateOnly? day = null, FundAssetMix? mix = null, FundTargetInvestmentMix? target = null, FundInvestorCount? investors = null, bool taxed = false,
        bool complete = true) =>
        FundLimitCheck.Of(Fund, Valuation(day ?? FirstDay, complete), target ?? Target(), mix ?? Mix(), investors ?? Many(), taxed, RunId, At);
}
