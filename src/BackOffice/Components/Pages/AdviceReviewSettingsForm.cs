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

    private readonly HashSet<string> _ticked;

    private readonly bool _stored;

    private AdviceReviewSettingsForm(AdviceReviewSettingsItem stored)
    {
        ReviewMonths = stored.ReviewMonths;
        RiskProfileMonths = stored.RiskProfileMonths;
        _ticked = [.. stored.Kinds];
        _stored = stored.Kinds.Contains(AssignedWithoutAdvice);
    }

    public int? ReviewMonths { get; set; }

    public int? RiskProfileMonths { get; set; }

    /// <summary>The group set from the item; a missing member reads as the starting values (advice-review R34).</summary>
    public static AdviceReviewSettingsForm From(AdviceReviewSettingsItem? item) =>
        new(item ?? new AdviceReviewSettingsItem(12, 36, [.. Kinds.Take(3)]));

    public bool Names(string kind) => _ticked.Contains(kind);

    public void Tick(string kind, bool ticked)
    {
        if (ticked)
        {
            _ticked.Add(kind);
        }
        else
        {
            _ticked.Remove(kind);
        }
    }

    /// <summary>BO-A22: a Save that newly ticks the accounts with no advice asks first. No other change does.</summary>
    public bool TurnsOn => Names(AssignedWithoutAdvice) && !_stored;

    public AdviceReviewSettingsItem ToBody() => new(
        MonthsLimits.Clamp(ReviewMonths), MonthsLimits.Clamp(RiskProfileMonths), [.. Kinds.Where(Names)]);
}
