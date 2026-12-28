namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a person can do with a fund tax quarter now (docs/features/fund-tax.md R40).</summary>
public enum FundTaxQuarterStep
{
    Release = 0,
    RecordPayment = 1,

    /// <summary>Fund-tax-statements R26: the exit notices of a quarter that is applied.</summary>
    MakeExitNotices = 2
}
