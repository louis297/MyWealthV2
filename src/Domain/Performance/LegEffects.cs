namespace MyWealthV2.Domain.Performance;

/// <summary>
/// The one place that says what a leg is to a return (account-performance R7, R8, R10, R11): the first row of the table
/// of R7 that applies. For a Reversal, <c>type</c> is the type of its original; its legs have the opposite signs, so
/// each has the same effect. A later fee kind or <see cref="TransactionType"/> is <see cref="LegEffect.None"/> until its
/// own spec says which row it is.
/// </summary>
public static class LegEffects
{
    public static LegEffect OfCash(
        TransactionType type, CashLegRole role, TaxKind? taxKind, FeeKind? feeKind, AdjustmentReason? adjustmentReason) =>
        role switch
        {
            CashLegRole.Tax => taxKind switch
            {
                TaxKind.Rwt or TaxKind.Nrwt => LegEffect.WithholdingTax,
                TaxKind.ForeignWithholding => LegEffect.ForeignTax,
                _ => LegEffect.None
            },
            CashLegRole.Fee => feeKind switch
            {
                FeeKind.Advisory => LegEffect.AdvisoryFee,
                FeeKind.Brokerage => LegEffect.TradeFee,
                _ => LegEffect.None
            },
            CashLegRole.Principal => type switch
            {
                TransactionType.Interest or TransactionType.Dividend => LegEffect.Income,
                TransactionType.TransferIn or TransactionType.TransferOut or TransactionType.Opening or TransactionType.CloseOut
                    or TransactionType.InternalTransfer or TransactionType.FxConversion => LegEffect.Flow,
                TransactionType.Adjustment when adjustmentReason != AdjustmentReason.CorporateAction => LegEffect.Flow,
                _ => LegEffect.None
            },
            _ => LegEffect.None
        };

    /// <param name="source">What made the Transaction; for a Reversal, what made its original (fund-tax R31).</param>
    public static LegEffect OfSecurity(
        TransactionType type, AdjustmentReason? adjustmentReason, decimal quantity, TransactionSourceKind source = TransactionSourceKind.Manual)
    {
        if (quantity == 0m)
        {
            // A change of cost alone is no flow: a return reads no cost.
            return LegEffect.None;
        }

        return type switch
        {
            TransactionType.StockIn or TransactionType.StockOut or TransactionType.OpeningHoldings => LegEffect.Flow,
            // Fund-tax R31: the unit holder's own tax, which the fund pays for them in units.
            TransactionType.UnitIssue or TransactionType.UnitCancellation when source == TransactionSourceKind.FundTax => LegEffect.WithholdingTax,
            TransactionType.Adjustment when adjustmentReason != AdjustmentReason.CorporateAction => LegEffect.Flow,
            _ => LegEffect.None
        };
    }

    /// <summary>
    /// Customer-performance R11: what a leg of <paramref name="effect"/> is to the performance of a Customer. A
    /// <see cref="LegEffect.Flow"/> leg of an <see cref="TransactionType.InternalTransfer"/> or an
    /// <see cref="TransactionType.FxConversion"/> whose other cash leg is on a Custodial account of the Customer is
    /// <see cref="LegEffect.Internal"/>; every other leg keeps its effect. For a Reversal, <paramref name="type"/> is the
    /// type of its original.
    /// </summary>
    public static LegEffect ForCustomer(LegEffect effect, TransactionType type, bool otherLegOnCustomer) =>
        effect == LegEffect.Flow
        && otherLegOnCustomer
        && type is TransactionType.InternalTransfer or TransactionType.FxConversion
            ? LegEffect.Internal
            : effect;

    /// <summary>Whether a leg of <paramref name="effect"/> is an external flow in the net or the gross figures (R7, R10).</summary>
    public static bool IsExternal(LegEffect effect, bool gross) =>
        effect is LegEffect.Flow or LegEffect.WithholdingTax || (gross && effect == LegEffect.AdvisoryFee);
}
