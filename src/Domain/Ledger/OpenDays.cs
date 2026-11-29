namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// Outside-date booking R6, R7: the days of a Custodial account on which a flow may still book a late record. Reads no
/// clock and no store.
/// </summary>
public static class OpenDays
{
    /// <summary>The first open day.</summary>
    public static DateOnly First(
        DateOnly lastFinalDay,
        DateOnly? valuedThrough,
        DateOnly? interestAccruedThrough,
        DateOnly? closureCompletedOn,
        DateOnly createdOn) => default;

    /// <summary>Whether <paramref name="day"/> is an open day.</summary>
    public static bool Contains(DateOnly first, DateOnly today, DateOnly day) => false;
}
