using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advice-review §8: the review of the advice of <c>/users/customers/{customerId}</c>. The reads take
/// <c>advice.read</c>, the writes <c>advice.manage</c> (R1).</summary>
public class AdviceReviews : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private const string Base = "{customerId:guid}/advice-review";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAdviceReview, Base).RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapGet(GetCustomerAdviceReviewReasons, $"{Base}/reasons").RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapPost(RaiseAdviceReviewReason, $"{Base}/reasons").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(CheckAdviceReview, $"{Base}/check").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(DecideNoNewAdvice, $"{Base}/decisions").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapGet(GetNoNewAdviceDecisions, $"{Base}/decisions").RequireAuthorization(Policies.AdviceRead);
    }

    [EndpointSummary("Get the review of a customer's advice")]
    [EndpointDescription("Whether the Customer is due for advice review and since when, when the platform last checked, the latest no-new-advice decision, the open reasons, the advice records that are looked at with their review days, and the current risk profile. Being due stops nothing.")]
    public static async Task<Ok<AdviceReviewDto>> GetAdviceReview(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetAdviceReviewQuery(customerId)));

    [EndpointSummary("List the advice review reasons of a customer")]
    [EndpointDescription("Every reason of the Customer, open and closed, newest first; filter status Open or Closed.")]
    public static async Task<Ok<PagedList<AdviceReviewReasonDto>>> GetCustomerAdviceReviewReasons(
        ISender sender,
        Guid customerId,
        string? status = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetCustomerAdviceReviewReasonsQuery(customerId, status, page, pageSize)));

    [EndpointSummary("Raise an advice review reason by hand")]
    [EndpointDescription("Says, with a note, why the advice of the Customer should be looked at again. The Customer is due for advice review until the reason is closed.")]
    public static async Task<Created<CreatedIdDto>> RaiseAdviceReviewReason(
        ISender sender, Guid customerId, RaiseAdviceReviewReasonCommand command)
    {
        command.CustomerId = customerId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/advice-review/reasons", new CreatedIdDto(id));
    }

    [EndpointSummary("Check the advice of a customer for review reasons now")]
    [EndpointDescription("Runs the advice review check of the Customer in the request, as the daily job does, and writes each reason it finds once. Takes no field.")]
    public static async Task<NoContent> CheckAdviceReview(
        ISender sender, Guid customerId, CheckAdviceReviewCommand? command = null)
    {
        command ??= new CheckAdviceReviewCommand();
        command.CustomerId = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Decide that no new advice is given")]
    [EndpointDescription("One person states, with a note, that they looked at the advice of the Customer again and gave no new advice; the open reasons named are closed. The list of reasons may be empty for a Customer with advice that is looked at. Keeps the working version of the fact find and the current risk profile assessment. 409 when the fact find was written in the meantime.")]
    public static async Task<Created<CreatedIdDto>> DecideNoNewAdvice(
        ISender sender, Guid customerId, DecideNoNewAdviceCommand command)
    {
        command.CustomerId = customerId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/advice-review/decisions", new CreatedIdDto(id));
    }

    [EndpointSummary("List the no-new-advice decisions of a customer")]
    [EndpointDescription("The decisions of the Customer, newest first, each with its note, the reasons it closed, and the fact find version and the risk profile assessment it kept.")]
    public static async Task<Ok<PagedList<NoNewAdviceDecisionDto>>> GetNoNewAdviceDecisions(
        ISender sender,
        Guid customerId,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetNoNewAdviceDecisionsQuery(customerId, page, pageSize)));
}
