using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Instruments;

/// <summary>Portfolio-purpose R10, R26: one asset category row of an Instrument, the category by name.</summary>
public sealed record AssetCategoryDto(string Category, int Percent)
{
    /// <summary>The rows in the order of the categories.</summary>
    public static IReadOnlyList<AssetCategoryDto> From(IEnumerable<InstrumentAssetCategory> rows) => rows
        .OrderBy(row => row.Category)
        .Select(row => new AssetCategoryDto(row.Category.ToString(), row.Percent))
        .ToList();
}
