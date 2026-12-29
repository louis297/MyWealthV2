using MyWealthV2.Domain.Instruments;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What an asset of a fund is: one of the nine asset categories, or not categorised by the firm (docs/features/fund-update.md R23).
/// </summary>
public enum FundAssetCategory
{
    CashAndCashEquivalents = AssetCategory.CashAndCashEquivalents,
    NewZealandFixedInterest = AssetCategory.NewZealandFixedInterest,
    InternationalFixedInterest = AssetCategory.InternationalFixedInterest,
    AustralasianEquities = AssetCategory.AustralasianEquities,
    InternationalEquities = AssetCategory.InternationalEquities,
    ListedProperty = AssetCategory.ListedProperty,
    UnlistedProperty = AssetCategory.UnlistedProperty,
    Commodities = AssetCategory.Commodities,
    Other = AssetCategory.Other,
    Unknown = 10
}

/// <summary>What one of the largest assets of a fund is (R25): its category, or a holding that is spread over several.</summary>
public enum FundAssetType
{
    CashAndCashEquivalents = FundAssetCategory.CashAndCashEquivalents,
    NewZealandFixedInterest = FundAssetCategory.NewZealandFixedInterest,
    InternationalFixedInterest = FundAssetCategory.InternationalFixedInterest,
    AustralasianEquities = FundAssetCategory.AustralasianEquities,
    InternationalEquities = FundAssetCategory.InternationalEquities,
    ListedProperty = FundAssetCategory.ListedProperty,
    UnlistedProperty = FundAssetCategory.UnlistedProperty,
    Commodities = FundAssetCategory.Commodities,
    Other = FundAssetCategory.Other,
    Unknown = FundAssetCategory.Unknown,
    DiversifiedFund = 11
}

/// <summary>An Instrument that a fund holds, with the asset categories the firm states for it, as they are at the read.</summary>
public sealed record FundInstrument(
    int Id, Guid PublicId, string Symbol, string Name, string? Country, IReadOnlyList<AssetCategoryInput> Categories, string? CategoryNote);

/// <summary>A holding that had a value, in the currency of its account.</summary>
public readonly record struct FundHoldingValue(int InstrumentId, decimal Value);

/// <summary>A counted account line of a fund valuation: the cash and the holdings of the account, and the rate that the line stores;
/// 1 for the base currency.</summary>
public sealed record FundAccountValue(string Currency, decimal Rate, decimal Cash, IReadOnlyList<FundHoldingValue> Holdings);

/// <summary>What a fund held at the end of a day, from its fund valuation and the stored valuations it names (R23, R25). <c>Owed</c> has the
/// value of each counted asset line that is no account: an amount that the fund is owed.</summary>
public sealed record FundAssetsOfDay(
    IReadOnlyList<FundAccountValue> Accounts, IReadOnlyList<decimal> Owed, IReadOnlyList<FundInstrument> Instruments, bool Complete, int MoneyDecimals)
{
    private readonly Dictionary<int, FundInstrument> _instruments = Instruments.ToDictionary(instrument => instrument.Id);

    /// <summary>R23: an amount of an account in the base currency.</summary>
    internal decimal Fold(FundAccountValue account, decimal amount) => Round(amount * account.Rate);

    internal decimal Round(decimal amount) => decimal.Round(amount, MoneyDecimals, MidpointRounding.AwayFromZero);

    internal FundInstrument InstrumentOf(FundHoldingValue holding) => _instruments[holding.InstrumentId];

    /// <summary>Each holding with its Instrument and its folded value.</summary>
    internal IEnumerable<(FundInstrument Instrument, decimal Value)> Holdings() =>
        Accounts.SelectMany(account => account.Holdings.Select(holding => (InstrumentOf(holding), Fold(account, holding.Value))));
}

/// <summary>The value of a fund in one asset category, and its share of the whole; <c>null</c> when the whole is 0 or below.</summary>
public sealed record FundCategoryValue(FundAssetCategory Category, decimal Value, decimal? Percent);

/// <summary>
/// What a fund held at the end of a day, by asset category (docs/features/fund-update.md R23). Nothing is forced to add up to 100.00.
/// <c>Uncategorised</c> names the Instruments behind <see cref="FundAssetCategory.Unknown"/>, and <c>OtherNotes</c> has what the firm says
/// of each one with a part in <see cref="FundAssetCategory.Other"/>, both by symbol; <c>HasAmountOwed</c> says that an amount the fund is
/// owed is in it too.
/// </summary>
public sealed record FundAssetMix(
    decimal Total, IReadOnlyList<FundCategoryValue> Categories, bool Complete, IReadOnlyList<string> Uncategorised, IReadOnlyList<string> OtherNotes,
    bool HasAmountOwed)
{
    /// <summary>Fund-limits R10: the share of <paramref name="category"/>, 0 for one that the mix does not have; <c>null</c> when the whole is
    /// 0 or below.</summary>
    public decimal? PercentOf(FundAssetCategory category) =>
        Total <= 0m ? null : Categories.FirstOrDefault(row => row.Category == category)?.Percent ?? 0m;

    public static FundAssetMix Of(FundAssetsOfDay assets)
    {
        ArgumentNullException.ThrowIfNull(assets);
        var parts = assets.Accounts.Select(account => (Category: FundAssetCategory.CashAndCashEquivalents, Value: assets.Fold(account, account.Cash)))
            .Concat(assets.Holdings().SelectMany(holding => Spread(assets, holding.Instrument, holding.Value)))
            .Concat(assets.Owed.Select(owed => (Category: FundAssetCategory.Other, Value: owed)))
            .GroupBy(part => part.Category, part => part.Value)
            .Select(values => (Category: values.Key, Value: values.Sum()))
            .Where(part => part.Value != 0m)
            .OrderBy(part => part.Category)
            .ToList();
        var total = parts.Sum(part => part.Value);
        var held = assets.Holdings().Where(holding => holding.Value != 0m).Select(holding => holding.Instrument).Distinct()
            .OrderBy(instrument => instrument.Symbol, StringComparer.Ordinal).ToList();
        return new FundAssetMix(
            total,
            [.. parts.Select(part => new FundCategoryValue(part.Category, part.Value, FundTopAssets.Percent(part.Value, total)))],
            assets.Complete,
            [.. held.Where(instrument => instrument.Categories.Count == 0).Select(instrument => instrument.Name)],
            [
                .. held.Where(instrument => instrument.Categories.Any(row => row.Category == AssetCategory.Other))
                    .Select(instrument => instrument.CategoryNote).OfType<string>()
            ],
            assets.Owed.Any(owed => owed != 0m));
    }

    /// <summary>R23: the last row takes what the others leave, so that the parts of a holding add up to it.</summary>
    private static IEnumerable<(FundAssetCategory Category, decimal Value)> Spread(FundAssetsOfDay assets, FundInstrument instrument, decimal value)
    {
        if (instrument.Categories.Count == 0)
        {
            yield return (FundAssetCategory.Unknown, value);
            yield break;
        }

        var left = value;
        var rows = instrument.Categories.OrderBy(row => row.Category).ToList();
        foreach (var row in rows[..^1])
        {
            var part = assets.Round(value * row.Percent / 100m);
            left -= part;
            yield return ((FundAssetCategory)row.Category, part);
        }

        yield return ((FundAssetCategory)rows[^1].Category, left);
    }
}

/// <summary>One of the largest assets of a fund: an Instrument over its fund accounts, or the cash of one currency, which has no
/// Instrument.</summary>
public sealed record FundTopAsset(string Name, FundInstrument? Instrument, FundAssetType Type, decimal Value, decimal? PercentOfNetAssetValue);

/// <summary>
/// The 10 largest assets of a fund at the end of a day, as shares of its net asset value (docs/features/fund-update.md R25). A fund owes
/// something on most days, so the shares can come to more than 100.
/// </summary>
public sealed record FundTopAssets(decimal? TotalPercent, IReadOnlyList<FundTopAsset> Items)
{
    public const int MaxItems = 10;

    public static FundTopAssets Of(FundAssetsOfDay assets, decimal netAssetValue)
    {
        ArgumentNullException.ThrowIfNull(assets);
        var cash = assets.Accounts
            .GroupBy(account => account.Currency, account => assets.Fold(account, account.Cash))
            .Select(values => Asset($"Cash ({values.Key})", null, FundAssetType.CashAndCashEquivalents, values.Sum()));
        var holdings = assets.Holdings()
            .GroupBy(holding => holding.Instrument, holding => holding.Value)
            .Select(values => Asset(values.Key.Name, values.Key, TypeOf(values.Key), values.Sum()));
        var items = cash.Concat(holdings)
            .Where(asset => asset.Value > 0m)
            .OrderByDescending(asset => asset.Value).ThenBy(asset => asset.Name, StringComparer.Ordinal)
            .Take(MaxItems)
            .ToList();
        return new FundTopAssets(Percent(items.Sum(asset => asset.Value), netAssetValue), items);

        FundTopAsset Asset(string name, FundInstrument? instrument, FundAssetType type, decimal value) =>
            new(name, instrument, type, value, Percent(value, netAssetValue));
    }

    /// <summary>A share with 2 decimals, half away from zero; <c>null</c> of a whole that is 0 or below.</summary>
    internal static decimal? Percent(decimal value, decimal whole) =>
        whole <= 0m ? null : decimal.Round(value / whole * 100m, 2, MidpointRounding.AwayFromZero);

    private static FundAssetType TypeOf(FundInstrument instrument) => instrument.Categories switch
    {
        [] => FundAssetType.Unknown,
        [var only] => (FundAssetType)only.Category,
        _ => FundAssetType.DiversifiedFund
    };
}
