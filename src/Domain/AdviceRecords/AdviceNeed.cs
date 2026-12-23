namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>Advice-records R21, R25: one thing a record still needs: the name the read gives it, and the refusal the give
/// answers for it.</summary>
public sealed record AdviceNeed(AdviceGap Gap, AdviceRefusal Refusal)
{
    public const string ScopeMessage = "Scope.Text is required before the advice record is given.";

    public const string ScopeExplainedOnMessage = "Scope.ExplainedOn is required before the advice record is given.";

    public const string ContentMessage = "An advice record needs a recommendation or OtherAdvice before it is given.";

    public const string ChangeFromEarlierMessage = "ChangeFromEarlier is required for an advice record that replaces another one.";

    public const string ReplacesMessage =
        "Replaces must be an advice record that is still given and that no other given advice record replaces.";

    /// <summary>Advice-disclosure R32: for the read. A give answers <c>disclosure_required</c> with the part that fails.</summary>
    public const string DisclosureMessage = "This firm gives advice only after its disclosure.";

    public const string ReasonsMessage = "Reasons of a recommendation is required before the advice record is given.";

    public const string RisksMessage = "Risks of a recommendation is required before the advice record is given.";

    public const string WhatChangesMessage = "WhatChanges of a recommendation is required for Change and Remove.";

    public const string DepartureReasonMessage =
        "A recommendation of a portfolio that does not name the customer's risk profile needs a DepartureReason.";

    public const string AssignMessage = "An Assign needs an account that follows no portfolio. Use Change or Keep.";

    public const string HeldMessage = "A Keep, a Change or a Remove needs an account that follows a portfolio.";

    public const string SamePortfolioMessage = "A Change needs a portfolio other than the one the account follows. Use Keep.";

    public const string PortfolioMessage = "PortfolioId of a recommendation must be an active portfolio.";

    public const string GoalsMessage = "GoalIds of a recommendation must be goals that the customer's fact find still names.";

    /// <summary>Goal-projections R30: for the give. The read says on each projection what it is missing.</summary>
    public const string ProjectionMessage = "A projection cannot be worked out. See what it is missing.";
}
