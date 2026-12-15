namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-review R10: the interval of a record and the day of its next review. No clock.</summary>
public static class ReviewSchedule
{
    /// <summary>The day of the next review, or null when the record has no interval: the last review day plus the
    /// smaller of <paramref name="ratingMonths"/> and, at the enhanced level, <paramref name="enhancedMonths"/>, in calendar
    /// months; a day the month lacks becomes its last day.</summary>
    public static DateOnly? NextReviewOn(DateOnly lastReviewedOn, int? ratingMonths, int? enhancedMonths, bool isEnhanced)
    {
        var interval = new[] { ratingMonths, isEnhanced ? enhancedMonths : null }.Where(months => months is not null).Min();
        return interval is { } months ? lastReviewedOn.AddMonths(months) : null;
    }

    /// <summary>Whether a record whose next review is <paramref name="nextReviewOn"/> is due on <paramref name="today"/>:
    /// on the day and after it.</summary>
    public static bool IsDue(DateOnly? nextReviewOn, DateOnly today) => nextReviewOn is { } next && next <= today;
}
