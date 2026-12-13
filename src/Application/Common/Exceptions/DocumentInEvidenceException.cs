namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>A verification rests on the document, so it and its copies cannot be removed (api-design §4.2
/// <c>document_in_evidence</c>; due-diligence-evidence R14, R19).</summary>
public sealed class DocumentInEvidenceException()
    : ProblemException(
        ProblemKind.Conflict,
        "document_in_evidence",
        "Conflict",
        "A verification rests on the document, so it and its copies cannot be removed.");
