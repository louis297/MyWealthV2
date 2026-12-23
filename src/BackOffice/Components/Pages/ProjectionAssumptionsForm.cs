namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A risk profile of the firm's current list with the return the firm assumes for it, or none.</summary>
public sealed class ProjectionReturnRow(string profile)
{
    public string Profile { get; } = profile;

    public decimal? Percent { get; set; }
}

/// <summary>Back-office-advice "Projection assumptions" (BO-A18): the document of a new version, the checks the page makes
/// itself, and the body.</summary>
public sealed class ProjectionAssumptionsForm
{
    public const int BasisLength = 500;
    public const decimal MaxPercent = 20m;

    public const string PercentProblem = "Enter a percentage from 0 to 20 with at most 2 decimal places.";

    public const string NoReturnProblem = "At least one risk profile needs a return.";

    private ProjectionAssumptionsForm(ProjectionAssumptionsItem current, IReadOnlyList<string> profiles)
    {
        Replaces = current.Version;
        Basis = current.Basis ?? "";
        InflationPercent = current.InflationPercent;
        ContributionGrowthPercent = current.ContributionGrowthPercent;
        SpendingReturnPercent = current.SpendingReturnPercent;
        Returns = profiles.Select(profile => new ProjectionReturnRow(profile) { Percent = ReturnFor(current, profile)?.Percent }).ToList();
        NotCarriedOver = current.Returns
            .Where(entry => !profiles.Contains(entry.Profile, StringComparer.OrdinalIgnoreCase))
            .Select(entry => entry.Profile)
            .ToList();
    }

    /// <summary>The number of the version the form started from.</summary>
    public int Replaces { get; }

    public string Basis { get; set; } = "";

    public decimal? InflationPercent { get; set; }

    public decimal? ContributionGrowthPercent { get; set; }

    public decimal? SpendingReturnPercent { get; set; }

    /// <summary>One row for each risk profile of the firm's current list, in its order.</summary>
    public IReadOnlyList<ProjectionReturnRow> Returns { get; } = [];

    /// <summary>The profiles of the version that are no longer on the list. Their returns are left behind.</summary>
    public IReadOnlyList<string> NotCarriedOver { get; } = [];

    public bool HasProblem =>
        new[] { InflationPercent, ContributionGrowthPercent, SpendingReturnPercent }.Any(percent => ProblemOf(percent) is not null)
        || ReturnProblems().Count > 0;

    /// <summary>What a percentage that must be there needs, or null.</summary>
    public static string? ProblemOf(decimal? percent) =>
        percent is >= 0m and <= MaxPercent && decimal.Round(percent.Value, 2) == percent ? null : PercentProblem;

    /// <summary>What the returns need. A row that is empty is a profile with no return.</summary>
    public IReadOnlyList<string> ReturnProblems()
    {
        var stated = Returns.Where(row => row.Percent is not null).ToList();
        return stated.Count == 0
            ? [NoReturnProblem]
            : stated.Where(row => ProblemOf(row.Percent) is not null).Select(row => $"{row.Profile}: {PercentProblem}").ToList();
    }

    public ProjectionAssumptionsInput ToBody() => new(
        Replaces,
        string.IsNullOrWhiteSpace(Basis) ? null : Basis.Trim(),
        InflationPercent,
        ContributionGrowthPercent,
        SpendingReturnPercent,
        Returns.Where(row => row.Percent is not null).Select(row => new ProfileReturnInput(row.Profile, row.Percent)).ToList());

    /// <summary>The return of <paramref name="profile"/> in a version, whatever the case of its name, or null.</summary>
    public static ProfileReturnItem? ReturnFor(ProjectionAssumptionsItem item, string profile) =>
        item.Returns.FirstOrDefault(entry => string.Equals(entry.Profile, profile, StringComparison.OrdinalIgnoreCase));


    /// <summary><paramref name="current"/> as a new document, beside <paramref name="profiles"/>, the names of the firm's current
    /// list.</summary>
    public static ProjectionAssumptionsForm From(ProjectionAssumptionsItem current, IReadOnlyList<string> profiles) => new(current, profiles);
}
