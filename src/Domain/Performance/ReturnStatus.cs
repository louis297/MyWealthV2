namespace MyWealthV2.Domain.Performance;

/// <summary>Why a return has a figure or not (account-performance R18, R21). Only <see cref="Ok"/> has a figure.</summary>
public enum ReturnStatus
{
    Ok = 0,
    OpeningIncomplete = 1,
    ClosingIncomplete = 2,
    FlowNotValued = 3,
    NoCapital = 4,
    NoSolution = 5
}

/// <summary>What a day of a period is to the time-weighted return (account-performance R13–R17, R26).</summary>
public enum ReturnDayStatus
{
    /// <summary>A usable day that closes a sub-period of one day.</summary>
    Daily = 0,

    /// <summary>The usable day that closes a sub-period longer than one day, across incomplete days.</summary>
    Bridged = 1,

    /// <summary>A day whose stored valuation is incomplete: no value, no factor, no index.</summary>
    Incomplete = 2,

    /// <summary>A usable day that closes a sub-period whose capital is 0 or below: no factor (R15).</summary>
    NoCapital = 3
}

/// <summary>Where the amount of a security flow came from (account-performance R9, R26).</summary>
public enum ReturnFlowSource
{
    StoredValuation = 0,
    PriceOfTheDay = 1
}
