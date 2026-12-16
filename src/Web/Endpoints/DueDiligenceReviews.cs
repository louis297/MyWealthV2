using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-review §8: the review of the due diligence record of <c>/users/customers/{customerId}</c>.
/// The reads, a reason by hand and the check on demand take <c>customers.manage</c> or <c>customers.manage-own</c>; the
/// no-update decision takes <c>due-diligence.approve</c> (R1).</summary>
public class DueDiligenceReviews : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private const string Base = "{customerId:guid}/due-diligence/review";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetDueDiligenceReview, Base).RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetCustomerReviewReasons, $"{Base}/reasons").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(RaiseReviewReason, $"{Base}/reasons").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(CheckDueDiligenceReview, $"{Base}/check").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(DecideNoUpdate, $"{Base}/no-update").RequireAuthorization(Policies.DueDiligenceApprove);
        groupBuilder.MapGet(GetNoUpdateDecisions, $"{Base}/decisions").RequireAuthorization(ManageOrOwn);
    }

    [EndpointSummary("List the review reasons of a customer's due diligence record")]
    [EndpointDescription("Every reason of the record that the caller may read, open and closed, newest first; filter status Open or Closed.")]
    public static async Task<Ok<PagedList<ReviewReasonDto>>> GetCustomerReviewReasons(
        ISender sender,
        Guid customerId,
        string? status = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetCustomerReviewReasonsQuery(customerId, status, page, pageSize)));

    [EndpointSummary("Raise a review reason by hand")]
    [EndpointDescription("Says, with a note, why the approved due diligence record should be looked at again. The record is due for review until the reason is closed.")]
    public static async Task<Created<CreatedIdDto>> RaiseReviewReason(ISender sender, Guid customerId, RaiseReviewReasonCommand command)
    {
        command.CustomerId = customerId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/review/reasons", new CreatedIdDto(id));
    }

    [EndpointSummary("Check a customer's due diligence record for review reasons now")]
    [EndpointDescription("Runs the review check of the approved record in the request, as the daily job does, and writes each reason it finds once.")]
    public static async Task<NoContent> CheckDueDiligenceReview(
        ISender sender,
        Guid customerId,
        CheckDueDiligenceReviewCommand command)
    {
        command.CustomerId = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Decide that no update is needed")]
    [EndpointDescription("One person states, with a note, that they reviewed what the firm holds about the Customer and that nothing needs to be updated; the reasons named are closed. A screening match that stands is refused. TenantAdmin only.")]
    public static async Task<Created<CreatedIdDto>> DecideNoUpdate(ISender sender, Guid customerId, DecideNoUpdateCommand command)
    {
        command.CustomerId = customerId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/review/decisions", new CreatedIdDto(id));
    }

    [EndpointSummary("List the no-update decisions of a customer's due diligence record")]
    [EndpointDescription("The no-update decisions of the record, newest first; the note only for a caller who approves.")]
    public static async Task<Ok<PagedList<NoUpdateDecisionDto>>> GetNoUpdateDecisions(
        ISender sender,
        Guid customerId,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetNoUpdateDecisionsQuery(customerId, page, pageSize)));

    [EndpointSummary("Get the review of a customer's due diligence record")]
    [EndpointDescription("Whether the approved record is due for review and since when, when it was last reviewed and checked, its open reasons as far as the caller may read them, and the expired documents it rests on; the next review day only for a caller who approves.")]
    public static async Task<Ok<DueDiligenceReviewDto>> GetDueDiligenceReview(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetDueDiligenceReviewQuery(customerId)));
}
