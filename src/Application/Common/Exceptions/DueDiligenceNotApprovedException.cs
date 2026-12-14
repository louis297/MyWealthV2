namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The Customer's due diligence record is not approved, so a Custodial account cannot be opened or reopened
/// (api-design §4.2 <c>due_diligence_not_approved</c>; due-diligence-decision R26, R27).</summary>
public sealed class DueDiligenceNotApprovedException()
    : ProblemException(
        ProblemKind.Rule,
        "due_diligence_not_approved",
        "Due diligence is not approved",
        "A Custodial account can be opened once the customer's due diligence record is approved.");
