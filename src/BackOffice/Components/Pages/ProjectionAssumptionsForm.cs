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

    public bool HasProblem => false;

    public static string? ProblemOf(decimal? percent) => null;

    public IReadOnlyList<string> ReturnProblems() => [];

    public ProjectionAssumptionsInput ToBody() => new(0, null, null, null, null, []);


    /// <summary><paramref name="current"/> as a new document, beside <paramref name="profiles"/>, the names of the firm's current
    /// list.</summary>
    public static ProjectionAssumptionsForm From(ProjectionAssumptionsItem current, IReadOnlyList<string> profiles) => new(current, profiles);
}
