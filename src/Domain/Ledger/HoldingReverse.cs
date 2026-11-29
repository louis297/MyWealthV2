namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// Reverse-in-any-order R8–R10: the reverse check of one holding. <see cref="LaterStatedQuantity"/> is the first walked
/// <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> leg that falls after the original and was written after it (R9), or none.
/// <see cref="Fault"/> is the fault of the walk with the leg of the original left out (R10), or none;
/// <see cref="FaultAlready"/> says whether the walk with the leg in has the same fault. <see cref="Balanced"/> says
/// whether the legs already left out sum to 0 in quantity and in cost (R10).
/// </summary>
public sealed record HoldingReverseCheck(
    HoldingLeg? LaterStatedQuantity,
    HoldingWalkFault? Fault,
    bool FaultAlready,
    bool Balanced)
{
    /// <summary>None of the three refuses the reverse.</summary>
    public bool Allowed => LaterStatedQuantity is null && Fault is null && Balanced;
}

/// <summary>
/// Reverse-in-any-order R8–R10: whether one holding allows the reverse of a Transaction. It reads no clock and no
/// store, and changes no input.
/// </summary>
public static class HoldingReverse
{
    /// <summary>
    /// Takes every security leg of one holding (the input of <see cref="HoldingWalk.Walk"/>) and the internal id of the
    /// Transaction to reverse, which must have a walked leg among them.
    /// </summary>
    public static HoldingReverseCheck Check(IEnumerable<HoldingLeg> legs, int transactionId)
    {
        var all = legs.ToList();
        var original = all
            .Where(leg => leg.TransactionId == transactionId && !HoldingWalk.IsLeftOut(leg))
            .OrderBy(leg => leg.BookedAt)
            .FirstOrDefault()
            ?? throw new DomainException("The transaction to reverse has no walked leg on this holding.");

        // R8: the walk as it will stand once the Reversal is written, which leaves the pair out.
        var without = all.Where(leg => leg.TransactionId != transactionId).ToList();

        // R9: a stated quantity that falls after the original (R7) and was written after it counted it.
        var stated = without
            .Where(leg => !HoldingWalk.IsLeftOut(leg) && HoldingWalk.IsStatedQuantity(leg.Type)
                          && leg.TransactionId > transactionId
                          && (leg.BookedAt > original.BookedAt
                              || (leg.BookedAt == original.BookedAt && leg.TransactionId > original.TransactionId)))
            .OrderBy(leg => leg.BookedAt)
            .ThenBy(leg => leg.TransactionId)
            .FirstOrDefault();

        // R10: a fault of the walk without the pair, and whether the walk with it has the same one.
        var fault = HoldingWalk.Walk(without).Fault;
        var before = fault is null ? null : HoldingWalk.Walk(all).Fault;
        var already = fault is not null && before is not null
                      && before.Kind == fault.Kind && before.Leg.TransactionId == fault.Leg.TransactionId;

        // R10: the legs already left out must cancel, or the holding cannot be rebuilt.
        var leftOut = without.Where(HoldingWalk.IsLeftOut).ToList();
        var balanced = leftOut.Sum(leg => leg.Quantity) == 0m && leftOut.Sum(leg => leg.Cost) == 0m;

        return new HoldingReverseCheck(stated, fault, already, balanced);
    }
}
