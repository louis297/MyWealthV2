namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Why a line of a fund income is not income or is not worked out (docs/features/fund-income.md R10 to R14, R17). A line
/// that is income or a deduction has none.</summary>
public enum FundIncomeLineReason
{
    /// <summary>The fair dividend rate periodic method already covers what the holding earns.</summary>
    FairDividendRateMethod = 0,

    /// <summary>The proceeds of a New Zealand share or of an exempt Australian share.</summary>
    ExcludedShareProceeds = 1,

    /// <summary>The FIF treatment is one the platform has no rule for.</summary>
    Treatment = 2,

    /// <summary>The stored valuation of the day before has no value for the holding.</summary>
    NotValued = 3,

    /// <summary>There is no rate row that folds the figure into NZD.</summary>
    NoRate = 4
}
