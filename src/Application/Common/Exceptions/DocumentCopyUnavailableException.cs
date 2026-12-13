namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The copy is recorded, and its bytes are missing from the store or are not the bytes that were uploaded
/// (api-design §4.2 <c>document_copy_unavailable</c>; due-diligence-evidence R20).</summary>
public sealed class DocumentCopyUnavailableException()
    : ProblemException(
        ProblemKind.Conflict,
        "document_copy_unavailable",
        "Conflict",
        "The copy is recorded, and its bytes are missing from the store or are not the bytes that were uploaded.");
