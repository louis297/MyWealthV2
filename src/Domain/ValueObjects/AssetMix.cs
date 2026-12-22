namespace MyWealthV2.Domain.ValueObjects;

/// <summary>
/// Portfolio-purpose R22 to R24: how the target weights of a portfolio are spread over the asset categories, worked out from
/// what people stated about its Instruments. A pure function of the lines it is given. It is not a level of risk.
/// </summary>
public sealed class AssetMix
{
    private AssetMix(IReadOnlyList<AssetShare> shares, decimal notCategorised, decimal? growthShare)
    {
        Shares = shares;
        NotCategorised = notCategorised;
        GrowthShare = growthShare;
    }

    /// <summary>R22: the categories with a share above 0, in the order of <see cref="AssetCategory"/>.</summary>
    public IReadOnlyList<AssetShare> Shares { get; }

    /// <summary>R23: the target weights of the lines whose Instrument has no row.</summary>
    public decimal NotCategorised { get; }

    /// <summary>R24: the share in equities and property, or null while a part is not categorised.</summary>
    public decimal? GrowthShare { get; }

    /// <summary>The mix of the lines of one portfolio, each a target weight with the rows of its Instrument.</summary>
    public static AssetMix Of(IReadOnlyList<(decimal TargetWeight, IReadOnlyList<InstrumentAssetCategory> Rows)> lines) =>
        new([], 0m, null);
}

/// <summary>The part of a portfolio in one asset category, in percent of its target weights. Exact: nothing is rounded.</summary>
public sealed record AssetShare(AssetCategory Category, decimal Share);
