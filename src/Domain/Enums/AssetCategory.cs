namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Portfolio-purpose R4: the kind of asset an Instrument is, or a part of it, as a person of the firm states it. The nine
/// categories of Schedule 21 clause 1(2) of the Financial Markets Conduct Regulations 2014, in their order. There is no value
/// for "not categorised": that is an Instrument with no row.
/// </summary>
public enum AssetCategory
{
    CashAndCashEquivalents = 1,

    /// <summary>Fixed-interest assets the country of which is New Zealand.</summary>
    NewZealandFixedInterest = 2,

    /// <summary>Fixed-interest assets the country of which is not New Zealand.</summary>
    InternationalFixedInterest = 3,

    /// <summary>Equities the country of which is Australia or New Zealand.</summary>
    AustralasianEquities = 4,

    /// <summary>Equities the country of which is not Australia or New Zealand.</summary>
    InternationalEquities = 5,

    ListedProperty = 6,

    UnlistedProperty = 7,

    Commodities = 8,

    /// <summary>R6: a note says what the asset is.</summary>
    Other = 9
}

public static class AssetCategoryExtensions
{
    /// <summary>R24: a growth asset, which is equities or property.</summary>
    public static bool IsGrowth(this AssetCategory category) =>
        category is AssetCategory.AustralasianEquities
            or AssetCategory.InternationalEquities
            or AssetCategory.ListedProperty
            or AssetCategory.UnlistedProperty;
}
