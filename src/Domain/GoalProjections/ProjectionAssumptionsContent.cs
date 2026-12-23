namespace MyWealthV2.Domain.GoalProjections;

/// <summary>
/// Goal-projections R6, R7: what one write of the projection assumptions carries, as it was sent: where the firm takes its
/// figures from, three percentages a year and a return for some of the firm's risk profiles. A value may be <c>null</c> here;
/// <see cref="Refusals"/> says what cannot be stored.
/// </summary>
public sealed class ProjectionAssumptionsContent(
    string? basis,
    decimal? inflationPercent,
    decimal? contributionGrowthPercent,
    decimal? spendingReturnPercent,
    IReadOnlyList<ProfileReturnEntry> returns)
{
    public const int BasisMaxLength = 500;

    public const int MaxReturns = 10;

    public const decimal MaxPercent = 20m;

    public const string BasisMessage = "Basis must be at most 500 characters.";

    public const string ReturnsMessage =
        "Returns must give 1 to 10 returns, each for a risk profile of the firm's current list named once, as a percentage from 0 to 20 with at most 2 decimal places.";

    public string? Basis { get; } = basis;

    /// <summary>The assumed rise of prices in a year.</summary>
    public decimal? InflationPercent { get; } = inflationPercent;

    /// <summary>The assumed rise, in a year, of what a Customer adds.</summary>
    public decimal? ContributionGrowthPercent { get; } = contributionGrowthPercent;

    /// <summary>The assumed return in a year while a sum is spent.</summary>
    public decimal? SpendingReturnPercent { get; } = spendingReturnPercent;

    public IReadOnlyList<ProfileReturnEntry> Returns { get; } = returns;

    /// <summary>R5: the assumptions of a Tenant for which none were written: the values of Schedule 7A of the Financial Markets
    /// Conduct Regulations 2014, for the profiles of the starting questionnaire. A start, and not a rule of law for a
    /// firm.</summary>
    public static ProjectionAssumptionsContent Starting { get; } = new(
        "The rates that Schedule 7A of the Financial Markets Conduct Regulations 2014 sets for the yearly projection of a KiwiSaver member.",
        2m,
        3.5m,
        2.5m,
        [
            new ProfileReturnEntry("Defensive", 1.5m),
            new ProfileReturnEntry("Conservative", 2.5m),
            new ProfileReturnEntry("Balanced", 3.5m),
            new ProfileReturnEntry("Growth", 4.5m),
            new ProfileReturnEntry("Aggressive", 5.5m)
        ]);

    /// <summary>R6: the message of a percentage that is not there or is none.</summary>
    public static string PercentMessage(string field) =>
        $"{field} is required and must be a percentage from 0 to 20 with at most 2 decimal places.";

    /// <summary>R6, R7: what cannot be stored, each key once; empty when it can. Without <paramref name="currentProfiles"/>, the
    /// names of the firm's current list, the names of the returns are not looked up.</summary>
    public IReadOnlyList<GoalProjectionRefusal> Refusals(IReadOnlyCollection<string>? currentProfiles = null)
    {
        var refusals = new List<GoalProjectionRefusal>();
        AddIf(Normalise(Basis) is { Length: > BasisMaxLength }, nameof(Basis), BasisMessage);
        foreach (var (field, percent) in new[]
                 {
                     (nameof(InflationPercent), InflationPercent),
                     (nameof(ContributionGrowthPercent), ContributionGrowthPercent),
                     (nameof(SpendingReturnPercent), SpendingReturnPercent)
                 })
        {
            AddIf(!IsPercent(percent), field, PercentMessage(field));
        }

        AddIf(!AreReturns(currentProfiles), nameof(Returns), ReturnsMessage);
        return refusals;

        void AddIf(bool refused, string field, string message)
        {
            if (refused)
            {
                refusals.Add(new GoalProjectionRefusal(field, message));
            }
        }
    }

    /// <summary>A text trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private bool AreReturns(IReadOnlyCollection<string>? currentProfiles) =>
        Returns.Count is >= 1 and <= MaxReturns
        && Returns.All(row => IsPercent(row.Percent)
                              && Normalise(row.Profile) is { } name
                              && (currentProfiles is null || currentProfiles.Contains(name, StringComparer.OrdinalIgnoreCase)))
        && Returns.DistinctBy(row => Normalise(row.Profile), StringComparer.OrdinalIgnoreCase).Count() == Returns.Count;

    private static bool IsPercent(decimal? sent) =>
        sent is { } percent and >= 0m and <= MaxPercent && percent == decimal.Round(percent, 2);
}

/// <summary>Goal-projections R7: the return of a risk profile as sent.</summary>
public sealed class ProfileReturnEntry(string? profile, decimal? percent)
{
    public string? Profile { get; } = profile;

    public decimal? Percent { get; } = percent;
}
