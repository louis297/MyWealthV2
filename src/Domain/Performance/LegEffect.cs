namespace MyWealthV2.Domain.Performance;

/// <summary>What one cash or security leg is to a return (account-performance R7). Only <see cref="Flow"/> and
/// <see cref="WithholdingTax"/> are external flows; <see cref="AdvisoryFee"/> is one in the gross figures (R10).
/// <see cref="Internal"/> is a leg of the performance of a Customer only (customer-performance R11).</summary>
public enum LegEffect
{
    None = 0,
    Flow = 1,
    WithholdingTax = 2,
    AdvisoryFee = 3,
    TradeFee = 4,
    Income = 5,
    ForeignTax = 6,

    /// <summary>A <see cref="Flow"/> leg of a transfer or a conversion between two Custodial accounts of one Customer:
    /// money that moved inside what is measured, an external flow in no figure (customer-performance R11).</summary>
    Internal = 7
}
