namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// What the holding walk needs of one security leg (ledger-check §5). <paramref name="TransactionId"/> is the internal
/// <c>Transactions.Id</c>, which rises in the order of writing; it is the second ordering key (R4) and is not on the wire.
/// <paramref name="PairBookedAt"/> is the <c>bookedAt</c> of the other Transaction of a reversed pair: of the Reversal
/// when the Transaction is reversed, of the original when the leg is of a Reversal, or none. Only
/// <see cref="HoldingWalk.WalkAt"/> reads it (cost-on-a-past-day §5).
/// </summary>
public sealed record HoldingLeg(
    int TransactionId,
    Guid TransactionPublicId,
    DateTimeOffset BookedAt,
    TransactionType Type,
    bool Reversed,
    decimal Quantity,
    decimal Cost,
    DateTimeOffset? PairBookedAt = null);

/// <summary>
/// One step of a holding walk (R13): the leg, whether it releases cost, the quantity and the cost after it, the cost it
/// should carry and whether its stored cost differs. The cost figures are <c>null</c> from a fault on (R12).
/// </summary>
public sealed record HoldingWalkStep(
    int Sequence,
    HoldingLeg Leg,
    bool Releases,
    decimal QuantityAfter,
    decimal? CostAfter,
    decimal? ExpectedCost,
    bool Differs);

/// <summary>The first fault of a walk (R11) and the step it is at.</summary>
public sealed record HoldingWalkFault(HoldingWalkFaultKind Kind, int Sequence, HoldingLeg Leg);

/// <summary>
/// The result of a holding walk (R13): the steps in order, the quantity and the cost at the end (the cost is
/// <c>null</c> after a fault), how many legs were left out (R5), and the fault, or none.
/// </summary>
public sealed record HoldingWalkResult(
    IReadOnlyList<HoldingWalkStep> Steps,
    decimal Quantity,
    decimal? Cost,
    int LeftOut,
    HoldingWalkFault? Fault)
{
    /// <summary>How many legs differ (R9).</summary>
    public int DifferingLegs => Steps.Count(step => step.Differs);
}

/// <summary>
/// Backdated-entries R12: the position of a holding at the place of an entry. <see cref="Cost"/> is <c>null</c> when the
/// walk has a fault before the place (<see cref="FaultBefore"/>, R17). <see cref="LaterStatedQuantity"/> is the first
/// walked <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> leg after the place (R16). <see cref="Backdated"/> says whether a
/// walked leg falls after the place (R5).
/// </summary>
public sealed record HoldingPosition(
    decimal Quantity,
    decimal? Cost,
    HoldingWalkFault? FaultBefore,
    HoldingLeg? LaterStatedQuantity,
    bool Backdated);

/// <summary>The faults of a holding walk, in the order they are tested at a step (R11).</summary>
public enum HoldingWalkFaultKind
{
    ReleaseFromNothing = 0,
    NegativeQuantity = 1,
    NegativeCost = 2,
    CostWithoutQuantity = 3
}

/// <summary>
/// The holding walk (ledger-check R3–R13): the security legs of one <c>(Account, Instrument)</c> in the order
/// <c>bookedAt</c>, then the internal Transaction id, with a reversed Transaction and every Reversal left out. A fact
/// leg adds its stored quantity and cost; a releasing leg takes <see cref="AverageCost.Release"/> with 4 places. It
/// reads no clock and no store, and changes no input.
/// </summary>
public static class HoldingWalk
{
    /// <summary>The scale of the cost column (holdings R13), the places posting releases with.</summary>
    public const int CostDecimalPlaces = 4;

    /// <summary>R6: the security leg of a <c>Sell</c> or a <c>StockOut</c>, and of a <c>UnitCancellation</c> (fund-dealing
    /// R21), releases cost; every other leg is a fact.</summary>
    public static bool IsReleasing(TransactionType type) =>
        type is TransactionType.Sell or TransactionType.StockOut or TransactionType.UnitCancellation;

    /// <summary>R5: a leg of a reversed Transaction or of a Reversal is not walked.</summary>
    public static bool IsLeftOut(HoldingLeg leg) => leg.Reversed || leg.Type == TransactionType.Reversal;

    /// <summary>R4–R13. The function sorts its input itself.</summary>
    public static HoldingWalkResult Walk(IEnumerable<HoldingLeg> legs) => Walk(legs.ToList(), IsLeftOut);

    /// <summary>
    /// Cost-on-a-past-day R3–R8: the walk of the legs booked before <paramref name="cutAt"/>. A reversed Transaction and
    /// its Reversal are left out only when both are booked before the cut; otherwise each is walked as its type says, so a
    /// Reversal without its original is a fact leg (R6). Every reversed leg and every Reversal must carry
    /// <see cref="HoldingLeg.PairBookedAt"/>. The steps, the release and the faults are those of <see cref="Walk(IEnumerable{HoldingLeg})"/>.
    /// </summary>
    public static HoldingWalkResult WalkAt(IEnumerable<HoldingLeg> legs, DateTimeOffset cutAt)
    {
        // R4: a leg booked at or after the cut is not read.
        var inCut = legs.Where(leg => leg.BookedAt < cutAt).ToList();
        if (inCut.Any(leg => IsLeftOut(leg) && leg.PairBookedAt is null))
        {
            throw new DomainException("A cut walk needs the bookedAt of the other Transaction of every reversed pair.");
        }

        // R5: a pair is left out only when both of its Transactions are booked before the cut.
        return Walk(inCut, leg => IsLeftOut(leg) && leg.PairBookedAt < cutAt);
    }

    private static HoldingWalkResult Walk(List<HoldingLeg> all, Func<HoldingLeg, bool> leftOut)
    {
        var walked = all
            .Where(leg => !leftOut(leg))
            .OrderBy(leg => leg.BookedAt)
            .ThenBy(leg => leg.TransactionId)
            .ToList();

        // R7: the start.
        var quantity = 0m;
        var cost = 0m;
        HoldingWalkFault? fault = null;
        var steps = new List<HoldingWalkStep>(walked.Count);
        foreach (var leg in walked)
        {
            var sequence = steps.Count + 1;
            var releases = IsReleasing(leg.Type);
            var before = quantity;
            quantity += leg.Quantity;

            // R12: from the step of a fault on, the quantity only.
            if (fault is not null)
            {
                steps.Add(new HoldingWalkStep(sequence, leg, releases, quantity, null, null, false));
                continue;
            }

            // R11: a release from nothing has no average, so it is tested before the cost is worked out.
            var expected = 0m;
            var kind = releases && before == 0m ? HoldingWalkFaultKind.ReleaseFromNothing : (HoldingWalkFaultKind?)null;
            if (kind is null)
            {
                // R9: a releasing leg takes the average, and its stored cost does not move the walk. R8: a fact leg
                // carries the cost it has.
                expected = releases ? -AverageCost.Release(cost, -leg.Quantity, before, CostDecimalPlaces) : leg.Cost;
                kind = Fault(quantity, cost + expected);
            }

            if (kind is { } first)
            {
                fault = new HoldingWalkFault(first, sequence, leg);
                steps.Add(new HoldingWalkStep(sequence, leg, releases, quantity, null, null, false));
                continue;
            }

            cost += expected;
            steps.Add(new HoldingWalkStep(sequence, leg, releases, quantity, cost, expected, leg.Cost != expected));
        }

        return new HoldingWalkResult(
            steps, quantity, fault is null ? cost : null, all.Count - walked.Count, fault);
    }

    /// <summary>Backdated-entries R4, R12: the walk cut after every leg whose <c>BookedAt</c> is not later than
    /// <paramref name="bookedAt"/>.</summary>
    public static HoldingPosition PositionAt(IEnumerable<HoldingLeg> legs, DateTimeOffset bookedAt)
    {
        var all = legs.ToList();

        // R4: a new entry has the highest id, so a leg of the same instant falls before its place.
        var before = Walk(all.Where(leg => leg.BookedAt <= bookedAt));
        var later = all
            .Where(leg => leg.BookedAt > bookedAt && !IsLeftOut(leg))
            .OrderBy(leg => leg.BookedAt)
            .ThenBy(leg => leg.TransactionId)
            .ToList();
        var stated = later.FirstOrDefault(leg => IsStatedQuantity(leg.Type));
        return new HoldingPosition(before.Quantity, before.Cost, before.Fault, stated, later.Count > 0);
    }

    /// <summary>Backdated-entries R16: a <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> leg stores a change worked out from
    /// a stated total.</summary>
    public static bool IsStatedQuantity(TransactionType type) =>
        type is TransactionType.Split or TransactionType.Bonus or TransactionType.Scrip;

    /// <summary>R11, after <c>ReleaseFromNothing</c>: the faults of the state after a leg, in their order.</summary>
    private static HoldingWalkFaultKind? Fault(decimal quantity, decimal cost) =>
        quantity < 0m ? HoldingWalkFaultKind.NegativeQuantity
        : cost < 0m ? HoldingWalkFaultKind.NegativeCost
        : quantity == 0m && cost != 0m ? HoldingWalkFaultKind.CostWithoutQuantity
        : null;
}
