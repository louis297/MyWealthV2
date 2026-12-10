using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.NetWorth.Queries.GetFundsUnderManagement;
using MyWealthV2.Application.NetWorth.Queries.GetFundsUnderManagementMovement;
using MyWealthV2.Application.NetWorth.Queries.GetNetWorth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyWealthV2.Web.Endpoints;

public class NetWorth : IEndpointGroup
{
    public static string RoutePrefix => "/net-worth";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetNetWorth).RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetFundsUnderManagement, "funds-under-management").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetFundsUnderManagementMovement, "funds-under-management/movement").RequireAuthorization(Policies.AccountsRead);
    }

    [EndpointSummary("Get current net worth")]
    [EndpointDescription("Returns the current per-currency net worth for the caller’s scope. Open accounts only.")]
    public static async Task<Ok<NetWorthDto>> GetNetWorth(
        ISender sender,
        Guid? tenantId = null,
        Guid? customerId = null)
    {
        var result = await sender.Send(new GetNetWorthQuery(tenantId, customerId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get the funds under management series")]
    [EndpointDescription("Returns the funds under management of the caller's scope for every day from `from` to `to`, from the stored valuations, per currency and folded into the Tenant's reporting currency. Custodial accounts only; days up to the last final day.")]
    public static async Task<Ok<FundsUnderManagementDto>> GetFundsUnderManagement(
        ISender sender,
        Guid? tenantId = null,
        string? from = null,
        string? to = null)
    {
        var result = await sender.Send(new GetFundsUnderManagementQuery(tenantId, from, to));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get the movement of funds under management")]
    [EndpointDescription("Returns how the funds under management of the caller's scope moved from `from` to `to`, both required, at most 366 days and up to the last final day: the folded total at the start and the end, what was paid in and paid out, the advisory fees and the investment result, per currency and per Adviser, the largest payments and every day. Custodial accounts only.")]
    public static async Task<Ok<FundsUnderManagementMovementDto>> GetFundsUnderManagementMovement(
        ISender sender,
        Guid? tenantId = null,
        string? from = null,
        string? to = null)
    {
        var result = await sender.Send(new GetFundsUnderManagementMovementQuery(tenantId, from, to));
        return TypedResults.Ok(result);
    }
}
