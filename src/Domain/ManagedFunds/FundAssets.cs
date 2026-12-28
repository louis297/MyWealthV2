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
    IReadOnlyList<FundAccountValue> Accounts, IReadOnlyList<decimal> Owed, IReadOnlyList<FundInstrument> Instruments, bool Complete, int MoneyDecimals);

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
    public static FundAssetMix Of(FundAssetsOfDay assets) => new(0m, [], false, [], [], false);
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

    public static FundTopAssets Of(FundAssetsOfDay assets, decimal netAssetValue) => new(0m, []);
}
