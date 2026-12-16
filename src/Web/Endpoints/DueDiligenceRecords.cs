using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-records §8: the due diligence record, a sub-resource of <c>/users/customers/{customerId}</c>.</summary>
public class DueDiligenceRecords : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerDueDiligence, "{customerId:guid}/due-diligence").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPut(SaveCustomerDueDiligence, "{customerId:guid}/due-diligence").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(SubmitDueDiligence, "{customerId:guid}/due-diligence/submit").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(ReturnDueDiligence, "{customerId:guid}/due-diligence/return").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(ApproveDueDiligence, "{customerId:guid}/due-diligence/approve")
            .RequireAuthorization(Policies.DueDiligenceApprove);
        groupBuilder.MapPost(DeclineDueDiligence, "{customerId:guid}/due-diligence/decline")
            .RequireAuthorization(Policies.DueDiligenceApprove);
        groupBuilder.MapPost(StartDueDiligenceSubmission, "{customerId:guid}/due-diligence/submissions").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(DiscardDueDiligenceSubmission, "{customerId:guid}/due-diligence/discard").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetDueDiligenceSubmissions, "{customerId:guid}/due-diligence/submissions").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetDueDiligenceSubmission, "{customerId:guid}/due-diligence/submissions/{number:int}")
            .RequireAuthorization(ManageOrOwn);
    }

    [EndpointSummary("Get a customer's due diligence record")]
    [EndpointDescription("Who the Customer is and why they are with the firm, and what the record still lacks. A Customer with no record reads as an empty item.")]
    public static async Task<Ok<DueDiligenceDto>> GetCustomerDueDiligence(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerDueDiligenceQuery(customerId)));

    [EndpointSummary("Save a customer's due diligence record")]
    [EndpointDescription("Replaces the whole document: the kind of holder, the Customer party's particulars and the relationship. A field left out is cleared. rowVersion is the one the read returned, null for the first write.")]
    public static async Task<NoContent> SaveCustomerDueDiligence(ISender sender, Guid customerId, SaveCustomerDueDiligenceCommand command)
    {
        command.Path = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Submit a customer's due diligence record")]
    [EndpointDescription("Submits the current submission for a decision. The record must have nothing missing and nothing unverified, else 400 due_diligence_not_ready.")]
    public static async Task<NoContent> SubmitDueDiligence(ISender sender, Guid customerId, SubmitDueDiligenceCommand command)
    {
        command.CustomerId = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Return a customer's due diligence record to preparation")]
    [EndpointDescription("Takes a submitted record back into preparation with a note. Not a decision: the submitter or a TenantAdmin may return it.")]
    public static async Task<NoContent> ReturnDueDiligence(ISender sender, Guid customerId, ReturnDueDiligenceCommand command)
    {
        command.CustomerId = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Approve a customer's due diligence record")]
    [EndpointDescription("Approves the submitted record with the level of due diligence and a risk rating of the firm's list with its reason. The person who submitted it cannot approve it.")]
    public static async Task<NoContent> ApproveDueDiligence(ISender sender, Guid customerId, ApproveDueDiligenceCommand command)
    {
        command.CustomerId = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Decline a customer's due diligence record")]
    [EndpointDescription("Declines the submitted record with a note that says why. The person who submitted it cannot decline it.")]
    public static async Task<NoContent> DeclineDueDiligence(ISender sender, Guid customerId, DeclineDueDiligenceCommand command)
    {
        command.CustomerId = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Start a new submission of a customer's due diligence record")]
    [EndpointDescription("After an approval or a decline: a new submission in preparation, a copy of the current one, with the next number. An approved submission stands until the new one is approved.")]
    public static async Task<Created<StartedSubmissionDto>> StartDueDiligenceSubmission(
        ISender sender, Guid customerId, StartDueDiligenceSubmissionCommand command)
    {
        command.CustomerId = customerId;
        var started = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/submissions/{started.Number}", started);
    }

    [EndpointSummary("Discard the submission in preparation of a customer's due diligence record")]
    [EndpointDescription("Gives up a submission started after a decision and clears what it held. The submission before it is the current one again.")]
    public static async Task<NoContent> DiscardDueDiligenceSubmission(
        ISender sender, Guid customerId, DiscardDueDiligenceSubmissionCommand command)
    {
        command.CustomerId = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the submissions of a customer's due diligence record")]
    [EndpointDescription("Newest number first. The rating, its reason and the note of an approval are read by a holder of due-diligence.approve only.")]
    public static async Task<Ok<PagedList<DueDiligenceSubmissionDto>>> GetDueDiligenceSubmissions(
        ISender sender, Guid customerId, int page = 1, int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetDueDiligenceSubmissionsQuery(customerId, page, pageSize)));

    [EndpointSummary("Get one submission of a customer's due diligence record")]
    [EndpointDescription("With its content and the verifications it rests on. A discarded submission has empty content.")]
    public static async Task<Ok<DueDiligenceSubmissionItemDto>> GetDueDiligenceSubmission(
        ISender sender, Guid customerId, int number) =>
        TypedResults.Ok(await sender.Send(new GetDueDiligenceSubmissionQuery(customerId, number)));
}
