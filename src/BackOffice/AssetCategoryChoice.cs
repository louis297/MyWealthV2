namespace MyWealthV2.BackOffice;

/// <summary>The asset category select and texts of the instrument pages (portfolio-purpose BO-I13, BO-I14, BO-I16).</summary>
public static class AssetCategoryChoice
{
    public static IReadOnlyList<string> Values { get; } = [];

    public static string Label(string? value) => "";

    public static string ListText(IReadOnlyList<AssetCategoryItem>? rows) => "";
}
