namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-decision R23: one risk rating of a Tenant, a name of the firm's scale and the band of the code it maps
/// to. An approval keeps both as they were (R20, R25). Due-diligence-enhanced R33: whether it needs the level
/// Enhanced, which an approval does not keep.
/// </summary>
public sealed record RiskRating(string Name, RiskBand Band)
{
    public const int NameMaxLength = 50;

    /// <summary>Due-diligence-enhanced R33: whether an approval with this rating needs the level Enhanced. Left out,
    /// it is the value of the band: true for High, false for the others.</summary>
    public bool RequiresEnhanced { get; init; } = Band == RiskBand.High;

    /// <summary>Due-diligence-review R31: after how many months a record with this rating is due for review again, or
    /// none. Left out, it is the value of the band: none for Low, 24 for Medium and 12 for High.</summary>
    public int? ReviewMonths { get; init; } = Band switch
    {
        RiskBand.Medium => 24,
        RiskBand.High => 12,
        _ => null
    };

    public const int MaxCount = 10;

    public const string ListMessage =
        "RiskRatings must list 1 to 10 ratings, each with a name of 1 to 50 characters used once and a band of Low, Medium or High.";

    /// <summary>R23: the starting list, Low, Medium and High, each with its own band; only High needs the level
    /// Enhanced (due-diligence-enhanced R33).</summary>
    public static IReadOnlyList<RiskRating> StartingList { get; } =
    [
        new("Low", RiskBand.Low),
        new("Medium", RiskBand.Medium),
        new("High", RiskBand.High)
    ];

    /// <summary>R23: the list with each name trimmed, or null when it is not a list of risk ratings; due-diligence-review
    /// R31: also when a rating's months are not none or 1 to 120.</summary>
    public static IReadOnlyList<RiskRating>? Clean(IReadOnlyList<RiskRating>? ratings)
    {
        if (ratings is null || ratings.Count is 0 or > MaxCount)
        {
            return null;
        }

        var clean = new List<RiskRating>(ratings.Count);
        foreach (var rating in ratings)
        {
            var name = rating?.Name?.Trim();
            if (name is not { Length: > 0 and <= NameMaxLength } || !Enum.IsDefined(rating!.Band)
                || !ReviewSettings.IsMonths(rating.ReviewMonths))
            {
                return null;
            }

            clean.Add(new RiskRating(name, rating.Band)
            {
                RequiresEnhanced = rating.RequiresEnhanced,
                ReviewMonths = rating.ReviewMonths
            });
        }

        return clean.Select(rating => rating.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == clean.Count
            ? clean
            : null;
    }
}
