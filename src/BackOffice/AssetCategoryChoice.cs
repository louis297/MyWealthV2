namespace MyWealthV2.BackOffice;

/// <summary>The asset category select and texts of the instrument pages (portfolio-purpose BO-I13, BO-I14, BO-I16).</summary>
public static class AssetCategoryChoice
{
    public const string NotCategorised = "Not categorised";

    public const string Explanation =
        "A share or a bond has one category at 100. A fund that holds more than one kind of asset gets a line for each kind. The percentages add up to 100.";

    /// <summary>The nine values a line may hold, in the order of the Regulations.</summary>
    public static IReadOnlyList<string> Values { get; } =
    [
        "CashAndCashEquivalents", "NewZealandFixedInterest", "InternationalFixedInterest", "AustralasianEquities",
        "InternationalEquities", "ListedProperty", "UnlistedProperty", "Commodities", "Other"
    ];

    /// <summary>BO-I14: the label of a value.</summary>
    public static string Label(string? value) => value switch
    {
        "CashAndCashEquivalents" => "Cash and cash equivalents",
        "NewZealandFixedInterest" => "New Zealand fixed interest",
        "InternationalFixedInterest" => "International fixed interest",
        "AustralasianEquities" => "Australasian equities",
        "InternationalEquities" => "International equities",
        "ListedProperty" => "Listed property",
        "UnlistedProperty" => "Unlisted property",
        "Other" => "Other (say what it is in the note)",
        _ => value ?? ""
    };

    /// <summary>BO-I16: the asset category column of the list.</summary>
    public static string ListText(IReadOnlyList<AssetCategoryItem>? rows) => rows switch
    {
        null or [] => NotCategorised,
        [var only] => Label(only.Category),
        _ => $"Several ({rows.Count})"
    };
}
