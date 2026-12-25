namespace MyWealthV2.Domain.Valuations;

/// <summary>What one valuation run did: the accounts (valuation-run R13) and then the managed funds (fund-valuation
/// R22).</summary>
/// <param name="FundsProcessed">The funds that had at least one day to value, a failed or a waiting one included.</param>
/// <param name="FundsWaiting">The funds that stopped at a day for which an account has no stored valuation.</param>
public sealed record ValuationRunCounts(
    int AccountsProcessed,
    int AccountsFailed,
    int DaysValued,
    int DaysIncomplete,
    int FundsProcessed,
    int FundsFailed,
    int FundsWaiting,
    int FundDaysValued,
    int FundDaysIncomplete);
