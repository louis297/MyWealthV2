using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Ledger replays (docs/features/ledger-replay.md §8). Top-level, as <c>/valuation-runs</c> is: the Tenant is
/// in the body or the query.</summary>
public class LedgerReplays : IEndpointGroup
{
    public static string RoutePrefix => "/ledger-replays";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(RepairLedger).RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("Repair the ledger of a tenant, an account or one holding")]
    [EndpointDescription(
        "Runs a ledger replay of every holding in the scope that the ledger check lists: restates the cost of each " +
        "releasing leg that differs from the holding walk and writes the Holdings row, with a record. A holding whose " +
        "walk has a fault is reported and not rebuilt. One database transaction per account. A repeat changes " +
        "nothing. SystemAdmin only.")]
    public static async Task<Ok<RepairLedgerResultDto>> RepairLedger(ISender sender, RepairLedgerCommand command) =>
        TypedResults.Ok(await sender.Send(command));
}
