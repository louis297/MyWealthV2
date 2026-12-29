namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a fund limit measures (docs/features/fund-limits.md R4).</summary>
public enum FundLimitKind
{
    /// <summary>The share of one asset category in what the fund holds, against the range of its target investment mix.</summary>
    MixRange = 0,

    /// <summary>The number of investors of a fund that is taxed.</summary>
    MinimumInvestors = 1,

    /// <summary>The share of the units that the largest investor of a fund that is taxed holds.</summary>
    MaximumInvestorInterest = 2
}

/// <summary>Whose limit it is (docs/features/fund-limits.md R3).</summary>
public enum FundLimitGroup
{
    /// <summary>The firm states it for the fund.</summary>
    InvestmentPolicy = 0,

    /// <summary>The Income Tax Act 2007 sets it for a fund that is a multi-rate PIE.</summary>
    PieRequirement = 1
}

/// <summary>Where a limit was on a day (docs/features/fund-limits.md R10, R11).</summary>
public enum FundLimitStatus
{
    Inside = 0,
    Outside = 1,
    NotChecked = 2
}

/// <summary>Why a limit was not checked on a day (docs/features/fund-limits.md R10, R11).</summary>
public enum FundLimitReason
{
    /// <summary>The fund valuation of the day left something out, so a share would be of the wrong whole.</summary>
    ValuationIncomplete = 0,

    /// <summary>What the fund held came to 0 or below.</summary>
    NoAssets = 1,

    /// <summary>No unit was on issue.</summary>
    NoUnits = 2
}
