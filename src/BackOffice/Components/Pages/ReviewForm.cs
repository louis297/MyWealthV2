namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence "Review" (BO-D9): the two changes and the months of the enhanced level.</summary>
public sealed class ReviewForm
{
    public IReadOnlyList<NamedChoice> Changes { get; } = [];

    public int? EnhancedReviewMonths { get; set; }

    public static ReviewForm From(ReviewSettingsItem? item) => new();

    public bool CanSave => false;

    public ReviewSettingsItem ToBody() => new([], null);
}
