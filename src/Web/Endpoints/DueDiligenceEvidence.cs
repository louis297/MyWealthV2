using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.DueDiligence.Reliance;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-evidence §8: the evidence of identity, under the due diligence record of
/// <c>/users/customers/{customerId}</c>.</summary>
public class DueDiligenceEvidence : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private const string Base = "{customerId:guid}/due-diligence";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage))
        .Build();

    private static readonly AuthorizationPolicy Manage = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerEvidence, $"{Base}/evidence").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(RecordIdentityDocument, $"{Base}/parties/{{partyId:guid}}/documents").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetIdentityDocument, $"{Base}/documents/{{documentId:guid}}").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapDelete(RemoveIdentityDocument, $"{Base}/documents/{{documentId:guid}}").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetIdentityDocumentReads, $"{Base}/documents/{{documentId:guid}}/reads").RequireAuthorization(Manage);
        groupBuilder.MapPost(UploadIdentityDocumentFile, $"{Base}/documents/{{documentId:guid}}/files").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(DownloadIdentityDocumentFile, $"{Base}/documents/{{documentId:guid}}/files/{{fileId:guid}}/content").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapDelete(RemoveIdentityDocumentFile, $"{Base}/documents/{{documentId:guid}}/files/{{fileId:guid}}").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(RecordIdentityVerification, $"{Base}/parties/{{partyId:guid}}/verifications").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(WithdrawIdentityVerification, $"{Base}/verifications/{{verificationId:guid}}/withdraw").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(AskIdentityCheck, $"{Base}/parties/{{partyId:guid}}/identity-checks").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(CancelIdentityCheck, $"{Base}/identity-checks/{{checkId:guid}}/cancel").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(CompleteVerificationLink, $"{Base}/verifications/{{verificationId:guid}}/link/complete").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(RequestVerificationRecords, $"{Base}/verifications/{{verificationId:guid}}/records/request").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(ReceiveVerificationRecords, $"{Base}/verifications/{{verificationId:guid}}/records/receive").RequireAuthorization(ManageOrOwn);
    }

    [EndpointSummary("Get a customer's evidence of identity")]
    [EndpointDescription("For each party of the due diligence record: what no verification covers, the identity documents with the number masked, their copies, and the verifications. Also whether this host takes a copy.")]
    public static async Task<Ok<CustomerEvidenceDto>> GetCustomerEvidence(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerEvidenceQuery(customerId)));

    [EndpointSummary("Record an identity document")]
    [EndpointDescription("Records a document of a party as fields, written once: its type, issuing country, number, dates and certification.")]
    public static async Task<Created<CreatedIdDto>> RecordIdentityDocument(
        ISender sender,
        Guid customerId,
        Guid partyId,
        RecordIdentityDocumentCommand command)
    {
        command.CustomerId = customerId;
        command.PartyId = partyId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/documents/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Remove an identity document")]
    [EndpointDescription("Removes a document on which no verification rests: its copies are deleted and its values cleared. The row stays with the reads of it.")]
    public static async Task<NoContent> RemoveIdentityDocument(ISender sender, Guid customerId, Guid documentId)
    {
        await sender.Send(new RemoveIdentityDocumentCommand(customerId, documentId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Get an identity document with its full number")]
    [EndpointDescription("The only response that holds a full document number. Each call is recorded before the response is produced.")]
    public static async Task<Ok<IdentityDocumentDto>> GetIdentityDocument(ISender sender, Guid customerId, Guid documentId) =>
        TypedResults.Ok(await sender.Send(new GetIdentityDocumentQuery(customerId, documentId)));

    [EndpointSummary("List the reads of an identity document")]
    [EndpointDescription("Who read the full number or a copy of the document, and when, newest first. For a TenantAdmin; also for a removed document.")]
    public static async Task<Ok<PagedList<DocumentReadDto>>> GetIdentityDocumentReads(
        ISender sender,
        Guid customerId,
        Guid documentId,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetIdentityDocumentReadsQuery(customerId, documentId, page, pageSize)));

    [EndpointSummary("Upload a copy of an identity document")]
    [EndpointDescription("The body is the bytes of one JPEG, PNG or PDF, with its Content-Type; not a form. No file name is kept. 409 document_upload_off when the host takes no copies.")]
    public static async Task<Created<CreatedIdDto>> UploadIdentityDocumentFile(
        ISender sender,
        HttpRequest request,
        Guid customerId,
        Guid documentId)
    {
        var id = await sender.Send(new UploadIdentityDocumentFileCommand
        {
            CustomerId = customerId,
            DocumentId = documentId,
            ContentType = request.ContentType,
            Content = request.Body
        });
        return TypedResults.Created(
            $"{RoutePrefix}/{customerId}/due-diligence/documents/{documentId}/files/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Download a copy of an identity document")]
    [EndpointDescription("The bytes as an attachment, never cached. Each call is recorded before the bytes are returned. 409 document_copy_unavailable when the bytes are missing or changed.")]
    public static async Task<IResult> DownloadIdentityDocumentFile(
        ISender sender,
        HttpResponse response,
        Guid customerId,
        Guid documentId,
        Guid fileId)
    {
        var file = await sender.Send(new DownloadIdentityDocumentFileQuery(customerId, documentId, fileId));
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(file.Content, file.ContentType, file.FileName);
    }

    [EndpointSummary("Remove a copy of an identity document")]
    [EndpointDescription("Deletes the bytes from the store and marks the copy removed, while no verification rests on the document.")]
    public static async Task<NoContent> RemoveIdentityDocumentFile(ISender sender, Guid customerId, Guid documentId, Guid fileId)
    {
        await sender.Send(new RemoveIdentityDocumentFileCommand(customerId, documentId, fileId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Record a verification of identity")]
    [EndpointDescription("The caller's statement that they verified the name or the date of birth of a party, by a method, from documents of the party, on a day. The platform copies the values from the record. rowVersion is the record's, as the staff read returned it.")]
    public static async Task<Created<CreatedIdDto>> RecordIdentityVerification(
        ISender sender,
        Guid customerId,
        Guid partyId,
        RecordIdentityVerificationCommand command)
    {
        command.CustomerId = customerId;
        command.PartyId = partyId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/evidence", new CreatedIdDto(id));
    }

    [EndpointSummary("Withdraw a verification of identity")]
    [EndpointDescription("Withdraws a verification with who, when and why. It stays on the record; a withdrawal is not undone.")]
    public static async Task<NoContent> WithdrawIdentityVerification(
        ISender sender,
        Guid customerId,
        Guid verificationId,
        WithdrawIdentityVerificationCommand command)
    {
        command.CustomerId = customerId;
        command.VerificationId = verificationId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Ask for an identity check")]
    [EndpointDescription("Asks the firm's identity check provider whether electronic sources hold the party's name, date of birth and, when one is named, an identity document. The worker sends it; the answer is stored on the check. The consent of the person is stated with it.")]
    public static async Task<Created<CreatedIdDto>> AskIdentityCheck(
        ISender sender,
        Guid customerId,
        Guid partyId,
        AskIdentityCheckCommand command)
    {
        command.CustomerId = customerId;
        command.PartyId = partyId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/evidence", new CreatedIdDto(id));
    }

    [EndpointSummary("Cancel an identity check")]
    [EndpointDescription("Cancels an identity check that waits for its answer. It is sent no more, and an answer that arrives for it is dropped. The check stays on the record.")]
    public static async Task<NoContent> CancelIdentityCheck(
        ISender sender,
        Guid customerId,
        Guid checkId,
        CancelIdentityCheckCommand command)
    {
        command.CustomerId = customerId;
        command.CheckId = checkId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Complete the link of a verification")]
    [EndpointDescription("Records that the open link of an electronic verification was made: the day, a note and, for a first payment, the deposit whose payer the bank named. A completion is not undone.")]
    public static async Task<NoContent> CompleteVerificationLink(
        ISender sender,
        Guid customerId,
        Guid verificationId,
        CompleteVerificationLinkCommand command)
    {
        command.CustomerId = customerId;
        command.VerificationId = verificationId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Record that the verification records were requested")]
    [EndpointDescription("Records the day the firm asked the other firm of a verification by reliance for the copies of what it used to verify. Nothing waits for them, and the platform counts no working days.")]
    public static async Task<NoContent> RequestVerificationRecords(
        ISender sender,
        Guid customerId,
        Guid verificationId,
        RequestVerificationRecordsCommand command)
    {
        command.CustomerId = customerId;
        command.VerificationId = verificationId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Record that the verification records were received")]
    [EndpointDescription("Records the day the copies of a verification by reliance came, with the documents of the party they are, which the verification rests on from then on, or a note of what came. A receipt is not undone.")]
    public static async Task<NoContent> ReceiveVerificationRecords(
        ISender sender,
        Guid customerId,
        Guid verificationId,
        ReceiveVerificationRecordsCommand command)
    {
        command.CustomerId = customerId;
        command.VerificationId = verificationId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
