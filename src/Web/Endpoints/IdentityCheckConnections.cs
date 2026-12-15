using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Configured identity check connections (docs/features/due-diligence-identity-checks.md R7).</summary>
public class IdentityCheckConnections : IEndpointGroup
{
    public static string RoutePrefix => "/identity-check-connections";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetIdentityCheckConnections).RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("List identity check connections")]
    [EndpointDescription("Returns the configured identity check connections with the state of their last send: name, adapter, the country where the provider holds what it is sent, and checks. SystemAdmin only.")]
    public static async Task<Ok<PagedList<IdentityCheckConnectionDto>>> GetIdentityCheckConnections(ISender sender)
    {
        var result = await sender.Send(new GetIdentityCheckConnectionsQuery());
        return TypedResults.Ok(result);
    }
}
