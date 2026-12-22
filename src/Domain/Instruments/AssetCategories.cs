namespace MyWealthV2.Domain.Instruments;

/// <summary>One row of an asset categories write: a category and its percentage, as they were sent (portfolio-purpose R5). A
/// value that cannot be stored is refused by <see cref="Instrument.AssetCategoryRefusals"/>.</summary>
public sealed record AssetCategoryInput(AssetCategory Category, decimal Percent);

/// <summary>Why an asset categories write cannot be stored: the field it belongs to and the message.</summary>
public sealed record AssetCategoryRefusal(string Field, string Message);
