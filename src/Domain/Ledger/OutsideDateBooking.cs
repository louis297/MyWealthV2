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

    /// <summary>
    /// R16, R17: whether an entry whose cash step is <paramref name="amount"/> fits at <paramref name="candidate"/>. An
    /// entry that adds cash always fits. One that takes cash fits when, with it placed at the candidate, the balance
    /// after its own step and after every later step is 0 or more. The cash is walked as booked: a reversed Transaction
    /// and a Reversal count, each at its own <c>bookedAt</c>.
    /// </summary>
    public static bool FitsCash(IEnumerable<CashWalkLeg> legsAsBooked, DateTimeOffset candidate, decimal amount)
    {
        if (amount >= 0m)
        {
            return true;
        }

        var entry = new CashWalkLeg(CandidateTransactionId, Guid.Empty, candidate, TransactionType.TransferOut, amount);
        return CashWalk.Walk(legsAsBooked.Append(entry)).FirstBelowZeroFrom(CandidateTransactionId) is null;
    }

    /// <summary>
    /// R19, R20: whether a security leg of <paramref name="quantity"/> (signed) fits at <paramref name="candidate"/>. It
    /// does not fit when the walk has a fault before the place, a <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> leg falls
    /// after it, a release takes more than the position at the place, or the plan of the holding with the leg is
    /// <c>Fault</c> or <c>Unbalanced</c>. A releasing leg takes the cost of <see cref="AverageCost.Release"/> on the
    /// position at the place; a fact leg keeps <paramref name="cost"/>.
    /// </summary>
    public static HoldingFit FitsHolding(
        IReadOnlyCollection<HoldingLeg> legs,
        DateTimeOffset candidate,
        TransactionType type,
        decimal quantity,
        decimal cost)
    {
        var position = HoldingWalk.PositionAt(legs, candidate);
        if (position.FaultBefore is not null || position.Cost is not { } costBefore || position.LaterStatedQuantity is not null)
        {
            return new HoldingFit(false, position, null, null);
        }

        var releasing = HoldingWalk.IsReleasing(type);
        if (releasing && -quantity > position.Quantity)
        {
            return new HoldingFit(false, position, null, null);
        }

        var legCost = releasing
            ? -AverageCost.Release(costBefore, -quantity, position.Quantity, HoldingWalk.CostDecimalPlaces)
            : cost;
        var leg = new HoldingLeg(CandidateTransactionId, Guid.Empty, candidate, type, false, quantity, legCost);
        var plan = HoldingRebuild.Plan([.. legs, leg], null);
        var fits = plan.Outcome is not (HoldingRebuildOutcome.Fault or HoldingRebuildOutcome.Unbalanced);
        return new HoldingFit(fits, position, leg, plan);
    }
}

/// <summary>
/// The answer of <see cref="OutsideDateBooking.FitsHolding"/>: whether the leg fits, the position at the candidate (its
/// quantity and cost are what a releasing leg releases from, R19), the candidate leg with its cost, and the plan of the
/// holding with the leg added.
/// </summary>
public sealed record HoldingFit(bool Fits, HoldingPosition Position, HoldingLeg? Leg, HoldingRebuildPlan? Plan);
