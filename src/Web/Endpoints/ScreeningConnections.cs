using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Configured screening connections (docs/features/due-diligence-screening.md R7).</summary>
public class ScreeningConnections : IEndpointGroup
{
    public static string RoutePrefix => "/screening-connections";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetScreeningConnections).RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("List screening connections")]
    [EndpointDescription("Returns the configured screening connections with the state of their last send: name, adapter, the country where the provider holds what it is sent, and checks. SystemAdmin only.")]
    public static async Task<Ok<PagedList<ScreeningConnectionDto>>> GetScreeningConnections(ISender sender)
    {
        var result = await sender.Send(new GetScreeningConnectionsQuery());
        return TypedResults.Ok(result);
    }
}
