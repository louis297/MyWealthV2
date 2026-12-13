namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The due diligence record has something missing or unverified, so it cannot be submitted; the read of the
/// record says what (api-design §4.2 <c>due_diligence_not_ready</c>; due-diligence-decision R7, R9).</summary>
public sealed class DueDiligenceNotReadyException()
    : ProblemException(
        ProblemKind.Rule,
        "due_diligence_not_ready",
        "Due diligence is not ready",
        "The due diligence record has something missing or unverified, so it cannot be submitted. The read of the record says what.");
