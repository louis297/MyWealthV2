namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// Outside-date booking R6, R7: the days of a Custodial account on which a flow may still book a late record. A day that
/// a stored result counts is not open, and no day before yesterday ever is. Reads no clock and no store.
/// </summary>
public static class OpenDays
{
    /// <summary>
    /// R6: the day after the latest of the last final day, <c>valuedThrough</c>, <c>interestAccruedThrough</c>,
    /// <c>advisoryFeeAccruedThrough</c> (advisory-fee-accrual R24) and the day the latest account closure completed, a
    /// <c>null</c> left out; never before the day the Account was created.
    /// </summary>
    public static DateOnly First(
        DateOnly lastFinalDay,
        DateOnly? valuedThrough,
        DateOnly? interestAccruedThrough,
        DateOnly? advisoryFeeAccruedThrough,
        DateOnly? closureCompletedOn,
        DateOnly createdOn)
    {
        var latest = lastFinalDay;
        foreach (var date in new[] { valuedThrough, interestAccruedThrough, advisoryFeeAccruedThrough, closureCompletedOn })
        {
            if (date is { } day && day > latest)
            {
                latest = day;
            }
        }

        var first = latest.AddDays(1);
        return first < createdOn ? createdOn : first;
    }

    /// <summary>R6: a day is open when it is not before <paramref name="first"/> and not after <paramref name="today"/>.</summary>
    public static bool Contains(DateOnly first, DateOnly today, DateOnly day) => day >= first && day <= today;
}
