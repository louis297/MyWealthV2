namespace MyWealthV2.Domain.Enums;

/// <summary>What a fee charges for (trade-fees R18). Later kinds are added by their own specs.</summary>
public enum FeeKind
{
    Brokerage = 0,

    /// <summary>The advisory fee, collected by the advisory fee run (advisory-fee-collection R11).</summary>
    Advisory = 1,

    /// <summary>The management fee of a managed fund, paid by the fund to the firm (fund-charges R30).</summary>
    Management = 2,

    /// <summary>An expense of a managed fund, paid by the fund to the firm (fund-charges R30).</summary>
    FundExpense = 3
}
