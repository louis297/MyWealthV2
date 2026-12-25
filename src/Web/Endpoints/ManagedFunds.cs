using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds;
using MyWealthV2.Application.ManagedFunds.Commands.ChangeManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.CloseManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.OpenFundAccount;
using MyWealthV2.Application.ManagedFunds.Commands.OpenManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.ReopenManagedFund;
using MyWealthV2.Application.ManagedFunds.Queries.GetManagedFundById;
using MyWealthV2.Application.ManagedFunds.Queries.GetManagedFunds;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.ManagedFunds.Valuations.Queries.GetFundValuationByDate;
using MyWealthV2.Application.ManagedFunds.Valuations.Queries.GetFundValuations;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The managed funds of a Tenant (docs/features/managed-funds.md §8), and the net asset value of each day
/// (docs/features/fund-valuation.md §8).</summary>
public class ManagedFunds : IEndpointGroup
{
    public static string RoutePrefix => "/managed-funds";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetManagedFunds).RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetManagedFund, "{id}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(OpenManagedFund).RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPut(ChangeManagedFund, "{id}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(CloseManagedFund, "{id}/close").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(ReopenManagedFund, "{id}/reopen").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(OpenFundAccount, "{id}/accounts").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundValuations, "{id}/valuations").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundValuationByDate, "{id}/valuations/{date}").RequireAuthorization(Policies.ManagedFundsRead);
    }

    [EndpointSummary("List managed funds")]
    [EndpointDescription("Returns a paged list of the managed funds of one tenant, sorted by name. A SystemAdmin sends tenantId; every other caller must not.")]
    public static async Task<Ok<PagedList<ManagedFundDto>>> GetManagedFunds(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        Guid? tenantId = null,
        string? enabledOnly = null)
    {
        var result = await sender.Send(new GetManagedFundsQuery(page, pageSize, tenantId, enabledOnly));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get a managed fund")]
    [EndpointDescription("Returns one managed fund by PublicId, with its accounts, its bank accounts and its accounts at a custodian.")]
    public static async Task<Ok<ManagedFundDetailDto>> GetManagedFund(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetManagedFundByIdQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Open a managed fund")]
    [EndpointDescription("Opens a managed fund of the current tenant. It has no account until one is opened on it. TenantAdmin only.")]
    public static async Task<Created<CreatedManagedFundDto>> OpenManagedFund(ISender sender, OpenManagedFundCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}", new CreatedManagedFundDto(id));
    }

    [EndpointSummary("Change a managed fund")]
    [EndpointDescription("Replaces the name, the start day, the supervisor's name and the custodian's name. The start day is fixed once the fund has an account or has been valued. The base currency never changes.")]
    public static async Task<NoContent> ChangeManagedFund(ISender sender, Guid id, ChangeManagedFundCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Close a managed fund")]
    [EndpointDescription("Closes a managed fund with no Open account. Idempotent.")]
    public static async Task<NoContent> CloseManagedFund(ISender sender, Guid id, CloseManagedFundCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Reopen a managed fund")]
    [EndpointDescription("Opens a Closed managed fund again. Idempotent.")]
    public static async Task<NoContent> ReopenManagedFund(ISender sender, Guid id, ReopenManagedFundCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Open an account of a managed fund")]
    [EndpointDescription("Opens the Custodial account of the fund in one currency. The fund needs an active bank account in the currency. TenantAdmin only.")]
    public static async Task<Created<CreatedAccountDto>> OpenFundAccount(ISender sender, Guid id, OpenFundAccountCommand command)
    {
        command.FundId = id;
        var accountId = await sender.Send(command);
        return TypedResults.Created($"/accounts/{accountId}", new CreatedAccountDto(accountId));
    }

    [EndpointSummary("List the fund valuations of a managed fund")]
    [EndpointDescription("Returns a paged list of the net asset value of each day of the fund, newest first. from and to are dates (yyyy-MM-dd, inclusive); complete is true or false.")]
    public static async Task<Ok<PagedList<FundValuationSummaryDto>>> GetFundValuations(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? from = null,
        string? to = null,
        string? complete = null,
        Guid? tenantId = null)
    {
        var result = await sender.Send(new GetFundValuationsQuery(id, page, pageSize, from, to, complete, tenantId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get the fund valuation of a day")]
    [EndpointDescription("Returns the net asset value of the fund for one day (yyyy-MM-dd) with its lines: one per fund account, and one per dividend that has gone ex and is not booked. A day that is not stored is 404.")]
    public static async Task<Ok<FundValuationDto>> GetFundValuationByDate(ISender sender, Guid id, string date, Guid? tenantId = null)
    {
        var item = await sender.Send(new GetFundValuationByDateQuery(id, date, tenantId));
        return TypedResults.Ok(item);
    }
}
