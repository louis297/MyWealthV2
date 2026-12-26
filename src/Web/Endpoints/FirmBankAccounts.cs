using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.FirmBankAccounts;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The bank accounts of the firm itself, into which its managed funds pay their charges
/// (docs/features/fund-charges.md R22).</summary>
public class FirmBankAccounts : IEndpointGroup
{
    public static string RoutePrefix => "/tenants/{tenantId}/firm-bank-accounts";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetFirmBankAccounts).RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapGet(GetFirmBankAccount, "{id}").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(CreateFirmBankAccount).RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(DisableFirmBankAccount, "{id}/disable").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(EnableFirmBankAccount, "{id}/enable").RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("List firm bank accounts")]
    [EndpointDescription("Returns a paged list of the bank accounts of the firm itself, one active per currency. SystemAdmin only.")]
    public static async Task<Ok<PagedList<FirmBankAccountDto>>> GetFirmBankAccounts(
        ISender sender, Guid tenantId, int page = 1, int pageSize = 20, string? enabledOnly = null) =>
        TypedResults.Ok(await sender.Send(new GetFirmBankAccountsQuery(tenantId, page, pageSize, enabledOnly)));

    [EndpointSummary("Get a firm bank account")]
    [EndpointDescription("Returns one bank account of the firm by PublicId. SystemAdmin only.")]
    public static async Task<Ok<FirmBankAccountDto>> GetFirmBankAccount(ISender sender, Guid tenantId, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetFirmBankAccountByIdQuery(tenantId, id)));

    [EndpointSummary("Add a firm bank account")]
    [EndpointDescription("Records the bank account of the firm itself in one currency. The managed funds of the tenant pay their charges into it. The platform never reads its statement. SystemAdmin only.")]
    public static async Task<Created<CreatedFirmBankAccountDto>> CreateFirmBankAccount(
        ISender sender, Guid tenantId, CreateFirmBankAccountCommand command)
    {
        command.RouteTenantId = tenantId;
        var id = await sender.Send(command);
        return TypedResults.Created($"/tenants/{tenantId}/firm-bank-accounts/{id}", new CreatedFirmBankAccountDto(id));
    }

    [EndpointSummary("Disable a firm bank account")]
    [EndpointDescription("Disables a bank account of the firm. Idempotent. SystemAdmin only.")]
    public static async Task<NoContent> DisableFirmBankAccount(ISender sender, Guid tenantId, Guid id, DisableFirmBankAccountCommand command)
    {
        (command.TenantId, command.Id) = (tenantId, id);
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Enable a firm bank account")]
    [EndpointDescription("Enables a bank account of the firm again. Idempotent. SystemAdmin only.")]
    public static async Task<NoContent> EnableFirmBankAccount(ISender sender, Guid tenantId, Guid id, EnableFirmBankAccountCommand command)
    {
        (command.TenantId, command.Id) = (tenantId, id);
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
