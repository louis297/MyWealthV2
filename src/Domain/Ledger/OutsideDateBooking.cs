using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// Outside-date booking R10–R13: whether a flow's Transaction may be booked at the last instant of its record's outside
/// date. A record that is not late, or whose day is not open, is booked at the platform time. Reads no clock and no store.
/// </summary>
public static class OutsideDateBooking
{
    /// <summary>R10: a record is late when its outside date is before the UTC date of <paramref name="now"/>.</summary>
    public static bool IsLate(DateOnly outsideDate, DateTimeOffset now) => outsideDate < LedgerDay.Of(now);

    /// <summary>
    /// R11, R12: <c>LedgerDay.Last</c> of the outside date when the record is late and its day is an open day; else none.
    /// Whether the entry fits there is decided by the fit checks.
    /// </summary>
    public static DateTimeOffset? Candidate(DateOnly outsideDate, DateTimeOffset now, DateOnly firstOpenDay) =>
        IsLate(outsideDate, now) && OpenDays.Contains(firstOpenDay, LedgerDay.Of(now), outsideDate)
            ? LedgerDay.Last(outsideDate)
            : null;
}
