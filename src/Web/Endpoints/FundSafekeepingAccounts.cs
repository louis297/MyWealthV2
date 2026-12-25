using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds;
using MyWealthV2.Application.SafekeepingAccounts;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The safekeeping accounts of one managed fund (docs/features/managed-funds.md R18).</summary>
public class FundSafekeepingAccounts : IEndpointGroup
{
    public static string RoutePrefix => "/tenants/{tenantId}/managed-funds/{fundId}/safekeeping-accounts";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetFundSafekeepingAccounts).RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapGet(GetFundSafekeepingAccount, "{id}").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(AddFundSafekeepingAccount).RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(DisableFundSafekeepingAccount, "{id}/disable").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(EnableFundSafekeepingAccount, "{id}/enable").RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("List fund safekeeping accounts")]
    [EndpointDescription("Returns a paged list of the safekeeping accounts of one managed fund, with their feed status. SystemAdmin only.")]
    public static async Task<Ok<PagedList<SafekeepingAccountDto>>> GetFundSafekeepingAccounts(
        ISender sender,
        Guid tenantId,
        Guid fundId,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetFundSafekeepingAccountsQuery(tenantId, fundId, page, pageSize)));

    [EndpointSummary("Get a fund safekeeping account")]
    [EndpointDescription("Returns one safekeeping account of the managed fund by PublicId. SystemAdmin only.")]
    public static async Task<Ok<SafekeepingAccountDto>> GetFundSafekeepingAccount(ISender sender, Guid tenantId, Guid fundId, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetFundSafekeepingAccountByIdQuery(tenantId, fundId, id)));

    [EndpointSummary("Add a fund safekeeping account")]
    [EndpointDescription("Records the account at a custodian that holds the fund's securities quoted in one currency. SystemAdmin only.")]
    public static async Task<Created<CreatedSafekeepingAccountDto>> AddFundSafekeepingAccount(
        ISender sender, Guid tenantId, Guid fundId, AddFundSafekeepingAccountCommand command)
    {
        command.RouteTenantId = tenantId;
        command.RouteFundId = fundId;
        var id = await sender.Send(command);
        return TypedResults.Created(
            $"/tenants/{tenantId}/managed-funds/{fundId}/safekeeping-accounts/{id}", new CreatedSafekeepingAccountDto(id));
    }

    [EndpointSummary("Disable a fund safekeeping account")]
    [EndpointDescription("Disables a safekeeping account of a managed fund. Idempotent.")]
    public static async Task<NoContent> DisableFundSafekeepingAccount(
        ISender sender, Guid tenantId, Guid fundId, Guid id, DisableFundSafekeepingAccountCommand command)
    {
        (command.TenantId, command.FundId, command.AccountId) = (tenantId, fundId, id);
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Enable a fund safekeeping account")]
    [EndpointDescription("Enables a safekeeping account of a managed fund again. Idempotent.")]
    public static async Task<NoContent> EnableFundSafekeepingAccount(
        ISender sender, Guid tenantId, Guid fundId, Guid id, EnableFundSafekeepingAccountCommand command)
    {
        (command.TenantId, command.FundId, command.AccountId) = (tenantId, fundId, id);
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
