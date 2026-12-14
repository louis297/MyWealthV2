using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The hits of the caller's firm (docs/features/due-diligence-screening.md R44).</summary>
public class ScreeningHits : IEndpointGroup
{
    public static string RoutePrefix => "/screening-hits";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetScreeningHits).RequireAuthorization(Policies.DueDiligenceScreen);
    }

    [EndpointSummary("List the screening hits of the firm")]
    [EndpointDescription("The hits of the caller's Tenant, the one seen first at the top, each with its Customer and party. Filters: status and kind, comma-separated. The list of what waits is status=Open,NotAMatchProposed. TenantAdmin only.")]
    public static async Task<Ok<PagedList<ScreeningHitDto>>> GetScreeningHits(
        ISender sender,
        string? status = null,
        string? kind = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetScreeningHitsQuery(status, kind, page, pageSize)));
}
