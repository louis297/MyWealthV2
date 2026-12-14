namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The record cannot be approved yet: a screening answer is missing, or a hit is not decided. The detail
/// names no hit (api-design §4.2 <c>due_diligence_not_screened</c>; due-diligence-screening R33, R34).</summary>
public sealed class DueDiligenceNotScreenedException()
    : ProblemException(
        ProblemKind.Rule,
        "due_diligence_not_screened",
        "Due diligence is not screened",
        "The record waits for its screening: an answer is missing or a hit is not decided.");
