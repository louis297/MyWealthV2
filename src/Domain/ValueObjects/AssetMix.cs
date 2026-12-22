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
    public static AssetMix Of(IReadOnlyList<(decimal TargetWeight, IReadOnlyList<InstrumentAssetCategory> Rows)> lines)
    {
        // A weight has 2 decimals and a percentage none, so a share has at most 4 and the division is exact.
        var shares = lines
            .SelectMany(line => line.Rows.Select(row => (row.Category, Share: line.TargetWeight * row.Percent / 100m)))
            .GroupBy(part => part.Category)
            .OrderBy(group => group.Key)
            .Select(group => new AssetShare(group.Key, group.Sum(part => part.Share)))
            .ToList();
        var notCategorised = lines.Where(line => line.Rows.Count == 0).Sum(line => line.TargetWeight);
        return new AssetMix(
            shares,
            notCategorised,
            notCategorised > 0m ? null : shares.Where(row => row.Category.IsGrowth()).Sum(row => row.Share));
    }
}

/// <summary>The part of a portfolio in one asset category, in percent of its target weights. Exact: nothing is rounded.</summary>
public sealed record AssetShare(AssetCategory Category, decimal Share);
