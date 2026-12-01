namespace MyWealthV2.Domain.AdvisoryFees;

/// <summary>Advisory-fee-collection R2: a billing period is a calendar month of UTC days, billed after it has ended.</summary>
public static class BillingPeriod
{
    /// <summary>R3, R30: the last day of the latest calendar month that ended on or before <paramref name="day"/>.</summary>
    public static DateOnly LastEndOnOrBefore(DateOnly day) =>
        day.Day == DateTime.DaysInMonth(day.Year, day.Month) ? day : new DateOnly(day.Year, day.Month, 1).AddDays(-1);
}
