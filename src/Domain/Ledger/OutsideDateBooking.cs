using MyWealthV2.Domain.Enums;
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

    /// <summary>The internal id the candidate entry takes in a walk: it is written last, so it falls after every leg
    /// already booked at the same instant (R13).</summary>
    public const int CandidateTransactionId = int.MaxValue;

    /// <summary>R16, R17: whether an entry of <paramref name="amount"/> fits at <paramref name="candidate"/>.</summary>
    public static bool FitsCash(IEnumerable<CashWalkLeg> legsAsBooked, DateTimeOffset candidate, decimal amount) => false;

    /// <summary>R19, R20: whether a security leg fits at <paramref name="candidate"/>.</summary>
    public static HoldingFit FitsHolding(
        IReadOnlyCollection<HoldingLeg> legs,
        DateTimeOffset candidate,
        TransactionType type,
        decimal quantity,
        decimal cost) => new(false, new HoldingPosition(0m, null, null, null, false), null, null);
}

/// <summary>
/// The answer of <see cref="OutsideDateBooking.FitsHolding"/>: whether the leg fits, the position at the candidate (its
/// quantity and cost are what a releasing leg releases from, R19), the candidate leg with its cost, and the plan of the
/// holding with the leg added.
/// </summary>
public sealed record HoldingFit(bool Fits, HoldingPosition Position, HoldingLeg? Leg, HoldingRebuildPlan? Plan);
