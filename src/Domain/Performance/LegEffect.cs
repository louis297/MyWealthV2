namespace MyWealthV2.Domain.Performance;

/// <summary>What one cash or security leg is to a return (account-performance R7). Only <see cref="Flow"/> and
/// <see cref="WithholdingTax"/> are external flows; <see cref="AdvisoryFee"/> is one in the gross figures (R10).</summary>
public enum LegEffect
{
    None = 0,
    Flow = 1,
    WithholdingTax = 2,
    AdvisoryFee = 3,
    TradeFee = 4,
    Income = 5,
    ForeignTax = 6
}
