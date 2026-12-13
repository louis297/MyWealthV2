namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>This host does not take copies of documents (api-design §4.2 <c>document_upload_off</c>;
/// due-diligence-evidence R18).</summary>
public sealed class DocumentUploadOffException()
    : ProblemException(
        ProblemKind.Conflict, "document_upload_off", "Conflict", "This host does not take copies of documents.");
