namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence "Review" (BO-D9): the two changes and the months of the enhanced level.</summary>
public sealed class ReviewForm
{
    private ReviewForm(IReadOnlyList<NamedChoice> changes) => Changes = changes;

    /// <summary>The two changes, in the order of the group.</summary>
    public IReadOnlyList<NamedChoice> Changes { get; }

    public int? EnhancedReviewMonths { get; set; }

    /// <summary>The group set from the item; a missing member reads as the starting values (due-diligence-review R30).</summary>
    public static ReviewForm From(ReviewSettingsItem? item)
    {
        var settings = item ?? new ReviewSettingsItem(["TaxResidencyChanged", "BankAccountName"], 12);
        IReadOnlyList<NamedChoice> changes =
        [
            new("TaxResidencyChanged", "Tax residency: the tax residency of the customer is no longer what the approval was shown"),
            new("BankAccountName", "Bank account name: a nominated bank account whose name does not hold the customer's name")
        ];
        foreach (var change in changes)
        {
            change.Ticked = settings.Changes.Contains(change.Name);
        }

        return new ReviewForm(changes) { EnhancedReviewMonths = settings.EnhancedReviewMonths };
    }

    public bool CanSave => DueDiligenceLimits.EnhancedReviewMonths.Holds(EnhancedReviewMonths);

    public ReviewSettingsItem ToBody() =>
        new(Changes.Where(change => change.Ticked).Select(change => change.Name).ToList(),
            DueDiligenceLimits.EnhancedReviewMonths.Clamp(EnhancedReviewMonths));
}
