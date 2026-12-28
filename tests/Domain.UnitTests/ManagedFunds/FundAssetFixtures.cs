using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>What the fund of docs/features/fund-update.md §1.1 held on 31 March 2028.</summary>
internal static class FundAssetFixtures
{
    public const decimal NetAssetValue = 838_687.04m;
    public const string GoldNote = "A gold bar in a vault";

    public static readonly FundInstrument Koru = Instrument(1, "KORU", "Koru Holdings", "NZ", (AssetCategory.AustralasianEquities, 100));
    public static readonly FundInstrument Haven = Instrument(2, "HAVEN", "Haven Property", "NZ", (AssetCategory.ListedProperty, 100));
    public static readonly FundInstrument Acme = Instrument(3, "ACME.SIM", "Acme Corporation", "US", (AssetCategory.InternationalEquities, 100));

    public static readonly FundInstrument World = Instrument(
        4, "WORLD.SIM", "World Fund", "US", (AssetCategory.InternationalEquities, 60), (AssetCategory.InternationalFixedInterest, 40));

    public static readonly FundInstrument Newco = Instrument(5, "NEWCO.SIM", "Newco", null);

    public static FundAssetsOfDay Example() => Assets(
        [
            new FundAccountValue("NZD", 1m, 109_800.00m, [new(Koru.Id, 396_000.00m), new(Haven.Id, 84_000.00m)]),
            new FundAccountValue("USD", 1.6600m, 4_000.00m, [new(Acme.Id, 96_000.00m), new(World.Id, 40_000.00m), new(Newco.Id, 10_000.00m)])
        ],
        [1_302.36m], Koru, Haven, Acme, World, Newco);

    public static FundAssetsOfDay Assets(IReadOnlyList<FundAccountValue> accounts, IReadOnlyList<decimal> owed, params FundInstrument[] instruments) =>
        new(accounts, owed, instruments, true, 2);

    public static FundInstrument Instrument(
        int id, string symbol, string name, string? country, params (AssetCategory Category, int Percent)[] categories) =>
        new(id, new Guid(id, 0, 0, new byte[8]), symbol, name, country, [.. categories.Select(row => new AssetCategoryInput(row.Category, row.Percent))],
            categories.Any(row => row.Category == AssetCategory.Other) ? GoldNote : null);
}
