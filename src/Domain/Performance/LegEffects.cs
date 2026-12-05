namespace MyWealthV2.Domain.Performance;

/// <summary>
/// The one place that says what a leg is to a return (account-performance R7, R8, R10, R11): the first row of the table
/// of R7 that applies. For a Reversal, <c>type</c> is the type of its original; its legs have the opposite signs.
/// </summary>
public static class LegEffects
{
    public static LegEffect OfCash(
        TransactionType type, CashLegRole role, TaxKind? taxKind, FeeKind? feeKind, AdjustmentReason? adjustmentReason) =>
        LegEffect.None;

    public static LegEffect OfSecurity(TransactionType type, AdjustmentReason? adjustmentReason, decimal quantity) =>
        LegEffect.None;

    /// <summary>Whether a leg of <paramref name="effect"/> is an external flow in the net or the gross figures (R7, R10).</summary>
    public static bool IsExternal(LegEffect effect, bool gross) => false;
}
