namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// What the holding walk needs of one security leg (ledger-check §5). <paramref name="TransactionId"/> is the internal
/// <c>Transactions.Id</c>, which rises in the order of writing; it is the second ordering key (R4) and is not on the wire.
/// </summary>
public sealed record HoldingLeg(
    int TransactionId,
    Guid TransactionPublicId,
    DateTimeOffset BookedAt,
    TransactionType Type,
    bool Reversed,
    decimal Quantity,
    decimal Cost);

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

    /// <summary>R6: the security leg of a <c>Sell</c> or a <c>StockOut</c> releases cost; every other leg is a fact.</summary>
    public static bool IsReleasing(TransactionType type) => type is TransactionType.Sell or TransactionType.StockOut;

    /// <summary>R5: a leg of a reversed Transaction or of a Reversal is not walked.</summary>
    public static bool IsLeftOut(HoldingLeg leg) => leg.Reversed || leg.Type == TransactionType.Reversal;

    /// <summary>R4–R13. The function sorts its input itself.</summary>
    public static HoldingWalkResult Walk(IEnumerable<HoldingLeg> legs)
    {
        var all = legs.ToList();
        var walked = all
            .Where(leg => !IsLeftOut(leg))
            .OrderBy(leg => leg.BookedAt)
            .ThenBy(leg => leg.TransactionId)
            .ToList();

        // R7: the start.
        var quantity = 0m;
        var cost = 0m;
        var steps = new List<HoldingWalkStep>(walked.Count);
        foreach (var leg in walked)
        {
            var releases = IsReleasing(leg.Type);
            decimal expected;
            if (releases)
            {
                // R9: the stored cost does not move the walk.
                var released = AverageCost.Release(cost, -leg.Quantity, quantity, CostDecimalPlaces);
                expected = -released;
            }
            else
            {
                // R8: a fact leg carries the cost it has.
                expected = leg.Cost;
            }

            quantity += leg.Quantity;
            cost += expected;
            steps.Add(new HoldingWalkStep(steps.Count + 1, leg, releases, quantity, cost, expected, leg.Cost != expected));
        }

        return new HoldingWalkResult(steps, quantity, cost, all.Count - walked.Count, null);
    }
}
