namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-review R10: the interval of a record and the day of its next review. No clock.</summary>
public static class ReviewSchedule
{
    /// <summary>The day of the next review, or null when the record has no interval.</summary>
    public static DateOnly? NextReviewOn(DateOnly lastReviewedOn, int? ratingMonths, int? enhancedMonths, bool isEnhanced) =>
        null;

    /// <summary>Whether a record whose next review is <paramref name="nextReviewOn"/> is due on <paramref name="today"/>.</summary>
    public static bool IsDue(DateOnly? nextReviewOn, DateOnly today) => false;
}
