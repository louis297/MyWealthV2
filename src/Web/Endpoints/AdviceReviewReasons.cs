using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advice-review R40: <c>GET /advice-review-reasons</c>, the list of what is due and why.</summary>
public class AdviceReviewReasons : IEndpointGroup
{
    public static string RoutePrefix => "/advice-review-reasons";

    public static void Map(RouteGroupBuilder groupBuilder) =>
        groupBuilder.MapGet(GetAdviceReviewReasons).RequireAuthorization(Policies.AdviceRead);

    [EndpointSummary("List the advice review reasons of the firm")]
    [EndpointDescription("The reasons of the Customers the caller sees, the one raised first at the top, each with its Customer. Filters status and kind, each one or more names, comma-separated, and customerId.")]
    public static async Task<Ok<PagedList<AdviceReviewReasonOfFirmDto>>> GetAdviceReviewReasons(
        ISender sender,
        string? status = null,
        string? kind = null,
        Guid? customerId = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetAdviceReviewReasonsQuery(status, kind, customerId, page, pageSize)));
}
