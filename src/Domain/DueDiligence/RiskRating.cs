namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-decision R23: one risk rating of a Tenant, a name of the firm's scale and the band of the code it maps
/// to. An approval keeps both as they were (R20, R25).
/// </summary>
public sealed record RiskRating(string Name, RiskBand Band)
{
    public const int NameMaxLength = 50;

    /// <summary>Due-diligence-enhanced R33: whether an approval with this rating needs the level Enhanced.</summary>
    public bool RequiresEnhanced { get; init; }

    public const int MaxCount = 10;

    public const string ListMessage =
        "RiskRatings must list 1 to 10 ratings, each with a name of 1 to 50 characters used once and a band of Low, Medium or High.";

    /// <summary>R23: the starting list, Low, Medium and High, each with its own band.</summary>
    public static IReadOnlyList<RiskRating> StartingList { get; } =
    [
        new("Low", RiskBand.Low),
        new("Medium", RiskBand.Medium),
        new("High", RiskBand.High)
    ];

    /// <summary>R23: the list with each name trimmed, or null when it is not a list of risk ratings.</summary>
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
            if (name is not { Length: > 0 and <= NameMaxLength } || !Enum.IsDefined(rating!.Band))
            {
                return null;
            }

            clean.Add(new RiskRating(name, rating.Band));
        }

        return clean.Select(rating => rating.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == clean.Count
            ? clean
            : null;
    }
}
