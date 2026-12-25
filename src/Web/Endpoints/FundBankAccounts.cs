using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The bank accounts of one managed fund (docs/features/managed-funds.md R17).</summary>
public class FundBankAccounts : IEndpointGroup
{
    public static string RoutePrefix => "/tenants/{tenantId}/managed-funds/{fundId}/bank-accounts";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetFundBankAccounts).RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapGet(GetFundBankAccount, "{id}").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(AddFundBankAccount).RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(DisableFundBankAccount, "{id}/disable").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(EnableFundBankAccount, "{id}/enable").RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("List fund bank accounts")]
    [EndpointDescription("Returns a paged list of the bank accounts of one managed fund, with their feed status. SystemAdmin only.")]
    public static async Task<Ok<PagedList<ClientMoneyAccountDto>>> GetFundBankAccounts(
        ISender sender,
        Guid tenantId,
        Guid fundId,
        int page = 1,
        int pageSize = 20,
        string? enabledOnly = null) =>
        TypedResults.Ok(await sender.Send(new GetFundBankAccountsQuery(tenantId, fundId, page, pageSize, enabledOnly)));

    [EndpointSummary("Get a fund bank account")]
    [EndpointDescription("Returns one bank account of the managed fund by PublicId. SystemAdmin only.")]
    public static async Task<Ok<ClientMoneyAccountDto>> GetFundBankAccount(ISender sender, Guid tenantId, Guid fundId, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetFundBankAccountByIdQuery(tenantId, fundId, id)));

    [EndpointSummary("Add a fund bank account")]
    [EndpointDescription("Records the bank account in which the fund's custodian holds the fund's cash in one currency. SystemAdmin only.")]
    public static async Task<Created<CreatedClientMoneyAccountDto>> AddFundBankAccount(
        ISender sender, Guid tenantId, Guid fundId, AddFundBankAccountCommand command)
    {
        command.RouteTenantId = tenantId;
        command.RouteFundId = fundId;
        var id = await sender.Send(command);
        return TypedResults.Created(
            $"/tenants/{tenantId}/managed-funds/{fundId}/bank-accounts/{id}", new CreatedClientMoneyAccountDto(id));
    }

    [EndpointSummary("Disable a fund bank account")]
    [EndpointDescription("Disables a bank account of a managed fund. Idempotent.")]
    public static async Task<NoContent> DisableFundBankAccount(
        ISender sender, Guid tenantId, Guid fundId, Guid id, DisableFundBankAccountCommand command)
    {
        (command.TenantId, command.FundId, command.AccountId) = (tenantId, fundId, id);
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Enable a fund bank account")]
    [EndpointDescription("Enables a bank account of a managed fund again. Idempotent.")]
    public static async Task<NoContent> EnableFundBankAccount(
        ISender sender, Guid tenantId, Guid fundId, Guid id, EnableFundBankAccountCommand command)
    {
        (command.TenantId, command.FundId, command.AccountId) = (tenantId, fundId, id);
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
