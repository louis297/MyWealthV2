using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-review R39: <c>GET /review-reasons</c>, the list of what is due and why.</summary>
public class ReviewReasons : IEndpointGroup
{
    public static string RoutePrefix => "/review-reasons";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetReviewReasons).RequireAuthorization(ManageOrOwn);
    }

    [EndpointSummary("List the review reasons of the firm")]
    [EndpointDescription("The review reasons of the Customers in the caller's scope that the caller may read, the one raised first at the top, each with its Customer; filters status and kind.")]
    public static async Task<Ok<PagedList<ReviewReasonOfFirmDto>>> GetReviewReasons(
        ISender sender,
        string? status = null,
        string? kind = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetReviewReasonsQuery(status, kind, page, pageSize)));
}
