namespace MyWealthV2.Domain.AdvisoryFees;

/// <summary>Advisory-fee-accrual R14, R16: the fee one day's total earns (8 decimals) and the effective annual rate
/// (4 decimals).</summary>
public sealed record DailyAdvisoryFee(decimal Amount, decimal EffectiveRatePercent);
