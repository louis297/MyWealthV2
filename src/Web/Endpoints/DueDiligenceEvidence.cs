using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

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
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn))
        .Build();

    private static readonly AuthorizationPolicy Manage = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerEvidence, $"{Base}/evidence").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(RecordIdentityDocument, $"{Base}/parties/{{partyId:guid}}/documents").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetIdentityDocument, $"{Base}/documents/{{documentId:guid}}").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapDelete(RemoveIdentityDocument, $"{Base}/documents/{{documentId:guid}}").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetIdentityDocumentReads, $"{Base}/documents/{{documentId:guid}}/reads").RequireAuthorization(Manage);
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
}
