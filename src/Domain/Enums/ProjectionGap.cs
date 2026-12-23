namespace MyWealthV2.Domain.Enums;

/// <summary>Goal-projections R29: what stops a projection from being worked out, in the order a read lists them. Never
/// stored.</summary>
public enum ProjectionGap
{
    /// <summary>The working version of the fact find no longer names the goal.</summary>
    Goal,

    /// <summary>The goal has no target date, or one that gives fewer than 1 or more than 100 years.</summary>
    TargetDate,

    /// <summary>An account that the projection names is not Open any more.</summary>
    Account,

    /// <summary>The current version of the assumptions gives no return for the profile.</summary>
    Return,

    /// <summary>The starting amount is below 0.</summary>
    StartingAmount
}
