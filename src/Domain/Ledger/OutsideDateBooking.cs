namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// Outside-date booking R10–R13: whether a flow's Transaction may be booked at the last instant of its record's outside
/// date. Reads no clock and no store.
/// </summary>
public static class OutsideDateBooking
{
    /// <summary>R10: whether the record is late.</summary>
    public static bool IsLate(DateOnly outsideDate, DateTimeOffset now) => false;

    /// <summary>R11: the candidate instant.</summary>
    public static DateTimeOffset? Candidate(DateOnly outsideDate, DateTimeOffset now, DateOnly firstOpenDay) => null;
}
