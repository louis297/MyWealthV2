namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-review R26 to R29: how an advice review reason was closed.</summary>
public enum AdviceReviewClosedHow
{
    /// <summary>An advice record was given that replaces the one it is about, or any record for a reason about the Customer.</summary>
    NewAdvice = 0,

    /// <summary>A person added an advice line to the assignment it is about.</summary>
    AdviceLinked = 1,

    /// <summary>The record was withdrawn, or the assignment removed.</summary>
    Ended = 2,

    /// <summary>A no-new-advice decision names it.</summary>
    Decision = 3
}
