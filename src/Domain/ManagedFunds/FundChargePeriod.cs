namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The accrual rows that a payment of a fund charge covers (docs/features/fund-charges.md R23): the day of the
/// earliest, the last day it pays through, their number, what they accrued, and the sum of their bases for a management
/// fee.</summary>
public sealed record FundChargePeriod(DateOnly From, DateOnly To, int Days, decimal Accrued, decimal? BaseTotal = null);
