namespace MyWealthV2.Domain.Enums;

/// <summary>What started an advisory fee run (advisory-fee-accrual R21).</summary>
public enum AdvisoryFeeRunTrigger
{
    /// <summary>The daily <c>worker</c> job (R22).</summary>
    Scheduled = 0,

    /// <summary>A SystemAdmin through a date (R23).</summary>
    Manual = 1,

    /// <summary>The fee step of one account closure, for its Account and the requester (advisory-fee-at-closure R6).</summary>
    AccountClosure = 2
}
