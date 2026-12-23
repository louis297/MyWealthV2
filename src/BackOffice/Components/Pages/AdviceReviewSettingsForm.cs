namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-advice "Review of advice" (BO-A20 to BO-A22): the two numbers, the five checkboxes, and whether a Save
/// ticks the one that asks first.</summary>
public sealed class AdviceReviewSettingsForm
{
    public const string AssignedWithoutAdvice = "AssignedWithoutAdvice";

    /// <summary>Advice-review R11, R14: from 1 to 120 months, or empty for none.</summary>
    public static readonly NumberLimits MonthsLimits = new(1, 120, true);

    /// <summary>Advice-review R34: the names of the setting, in the order of the page.</summary>
    public static readonly IReadOnlyList<string> Kinds =
        ["FactFindChanged", "RiskProfileChanged", "SuitedProfilesChanged", "PortfolioWeightsChanged", AssignedWithoutAdvice];

    public int? ReviewMonths { get; set; }

    public int? RiskProfileMonths { get; set; }

    public static AdviceReviewSettingsForm From(AdviceReviewSettingsItem? item) => new();

    public bool Names(string kind) => false;

    public void Tick(string kind, bool ticked)
    {
    }

    public bool TurnsOn => false;

    public AdviceReviewSettingsItem ToBody() => new(null, null, []);
}
