namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-records R21: what an advice record still needs before it is given, in the order of a read: first those of the
/// record, then those of a recommendation. It says what the platform asks for, not that advice without a gap is good.</summary>
public enum AdviceGap
{
    Scope = 0,
    ScopeExplainedOn = 1,
    Content = 2,
    ChangeFromEarlier = 3,
    Replaces = 4,
    Reasons = 5,
    Risks = 6,
    WhatChanges = 7,
    DepartureReason = 8,
    Account = 9,
    Portfolio = 10,
    Goals = 11,

    /// <summary>Advice-disclosure R32: the firm gives advice only after its disclosure, and the first stage is not complete. The
    /// last name of the record.</summary>
    Disclosure = 12
}
