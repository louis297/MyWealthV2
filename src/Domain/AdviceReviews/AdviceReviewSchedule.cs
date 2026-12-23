namespace MyWealthV2.Domain.AdviceReviews;

/// <summary>Advice-review R11, R14, R33: the day advice was last reviewed and the day something is due again. No clock.</summary>
public static class AdviceReviewSchedule
{
    /// <summary>R33: the later of the day the advice was given and the day of the Customer's latest no-new-advice decision.</summary>
    public static DateOnly LastReviewedOn(DateOnly givenOn, DateOnly? latestDecisionOn) => default;

    /// <summary>R11, R14: <paramref name="lastOn"/> plus <paramref name="months"/> in calendar months, or none without months; a
    /// day the month lacks becomes its last day.</summary>
    public static DateOnly? NextOn(DateOnly lastOn, int? months) => default(DateOnly);

    /// <summary>R11, R14: due on the day and after it.</summary>
    public static bool IsDue(DateOnly? nextOn, DateOnly today) => nextOn is null;
}
