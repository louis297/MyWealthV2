namespace MyWealthV2.Domain.Enums;

/// <summary>Why a broken fill's Transaction could not be reversed (trade-settlement R30), in the order tried.</summary>
public enum FillBreakHoldReason
{
    /// <summary>The Account is Closed.</summary>
    AccountClosed = 0,

    /// <summary>The reverse check of the fill's holding fails (reverse-in-any-order R24).</summary>
    LaterActivity = 1,

    /// <summary>A broken sell whose Reversal would leave less cash than what stays reserved (orders R36).</summary>
    InsufficientCash = 2,

    /// <summary>The fill's Transaction is booked in the closed period of the Tenant (period-close R22). Tested after
    /// <see cref="AccountClosed"/> and before <see cref="LaterActivity"/>.</summary>
    PeriodClosed = 3
}
