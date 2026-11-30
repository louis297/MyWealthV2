using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Ledger replays (docs/features/ledger-replay.md §8, tenant-admin-ledger-reads.md §8). Top-level, as
/// <c>/valuation-runs</c> is: a SystemAdmin names the Tenant in the body or the query; a TenantAdmin reads the own.</summary>
public class LedgerReplays : IEndpointGroup
{
    public static string RoutePrefix => "/ledger-replays";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetLedgerReplays).RequireAuthorization(Policies.LedgerReplaysRead);
        groupBuilder.MapGet(GetLedgerReplay, "{id:guid}").RequireAuthorization(Policies.LedgerReplaysRead);
        groupBuilder.MapPost(RepairLedger).RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("List ledger replays")]
    [EndpointDescription(
        "The records of the ledger replays of a tenant, newest first, with the cost before and after. Filters " +
        "accountId and instrumentId. A SystemAdmin sends tenantId; a TenantAdmin reads the own tenant and sends no " +
        "tenantId.")]
    public static async Task<Ok<PagedList<LedgerReplayDto>>> GetLedgerReplays(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        string? tenantId = null,
        string? accountId = null,
        string? instrumentId = null) =>
        TypedResults.Ok(await sender.Send(new GetLedgerReplaysQuery(page, pageSize, tenantId, accountId, instrumentId)));

    [EndpointSummary("Get a ledger replay")]
    [EndpointDescription(
        "One record with each restated leg and its cost before and after, in the order of the walk. A TenantAdmin " +
        "reads a record of the own tenant; another tenant's record is a 404.")]
    public static async Task<Ok<LedgerReplayItemDto>> GetLedgerReplay(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetLedgerReplayByIdQuery(id)));

    [EndpointSummary("Repair the ledger of a tenant, an account or one holding")]
    [EndpointDescription(
        "Runs a ledger replay of every holding in the scope that the ledger check lists: restates the cost of each " +
        "releasing leg that differs from the holding walk and writes the Holdings row, with a record. A holding whose " +
        "walk has a fault is reported and not rebuilt. One database transaction per account. A repeat changes " +
        "nothing. SystemAdmin only.")]
    public static async Task<Ok<RepairLedgerResultDto>> RepairLedger(ISender sender, RepairLedgerCommand command) =>
        TypedResults.Ok(await sender.Send(command));
}
