using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerChecks;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The ledger check of one tenant (docs/features/ledger-check.md §8, tenant-admin-ledger-reads.md §8).</summary>
public class LedgerChecks : IEndpointGroup
{
    public static string RoutePrefix => "/tenants/{tenantId}/ledger-check";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetLedgerCheck).RequireAuthorization(Policies.LedgerCheckRead);
    }

    [EndpointSummary("Check the ledger of a tenant")]
    [EndpointDescription(
        "Walks every holding and every account of the tenant in the order of bookedAt and lists the holdings whose " +
        "stored cost differs from the walk or whose walk has a fault, and the accounts whose cash was below 0 at a " +
        "step. Stores and repairs nothing. A SystemAdmin reads any tenant; a TenantAdmin reads the own tenant only, " +
        "and any other id is a 404.")]
    public static async Task<Ok<LedgerCheckDto>> GetLedgerCheck(ISender sender, Guid tenantId, string? accountId = null)
    {
        var item = await sender.Send(new GetLedgerCheckQuery(tenantId, accountId));
        return TypedResults.Ok(item);
    }
}
