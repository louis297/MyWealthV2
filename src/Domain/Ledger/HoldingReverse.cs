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
        return new HoldingReverseCheck(null, null, false, false);
    }
}
