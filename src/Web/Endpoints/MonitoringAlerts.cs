using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Account-monitoring §8: <c>/monitoring-alerts</c>. The reads and the closing take
/// <c>monitoring-alerts.manage</c>; an alert by hand takes <c>customers.manage</c> or <c>customers.manage-own</c> (R1).</summary>
public class MonitoringAlerts : IEndpointGroup
{
    public static string RoutePrefix => "/monitoring-alerts";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetMonitoringAlerts).RequireAuthorization(Policies.MonitoringAlertsManage);
        groupBuilder.MapGet(GetMonitoringAlert, "{id:guid}").RequireAuthorization(Policies.MonitoringAlertsManage);
        groupBuilder.MapPost(RaiseMonitoringAlert).RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(CloseMonitoringAlerts, "close").RequireAuthorization(Policies.MonitoringAlertsManage);
    }

    [EndpointSummary("List the alerts of the firm")]
    [EndpointDescription("The alerts of the caller's Tenant, the one raised first at the top; filters status, rule and customerId.")]
    public static async Task<Ok<PagedList<MonitoringAlertDto>>> GetMonitoringAlerts(
        ISender sender,
        string? status = null,
        string? rule = null,
        Guid? customerId = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetMonitoringAlertsQuery(status, rule, customerId, page, pageSize)));

    [EndpointSummary("Get an alert")]
    [EndpointDescription("One alert of the caller's Tenant, with its detail and how it was closed.")]
    public static async Task<Ok<MonitoringAlertDto>> GetMonitoringAlert(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetMonitoringAlertByIdQuery(id)));

    [EndpointSummary("Raise an alert by hand")]
    [EndpointDescription("Writes down, with a note, what a person of the firm saw about a Customer, for the people who read alerts. An Adviser cannot read it afterwards.")]
    public static async Task<Created<CreatedIdDto>> RaiseMonitoringAlert(ISender sender, RaiseMonitoringAlertCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Close alerts")]
    [EndpointDescription("Closes 1 to 50 open alerts of one Customer as Explained or Unexplained, with a note. Unexplained makes an approved due diligence record due for review.")]
    public static async Task<NoContent> CloseMonitoringAlerts(ISender sender, CloseMonitoringAlertsCommand command)
    {
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}

/// <summary>Account-monitoring R35: <c>GET /users/customers/{customerId}/account-activity</c>, with
/// <c>customers.manage</c> or <c>customers.manage-own</c> and the scope of every <c>/users/customers</c> route.</summary>
public class AccountActivity : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerAccountActivity, "{customerId:guid}/account-activity").RequireAuthorization(ManageOrOwn);
    }

    [EndpointSummary("Read the account activity of a customer")]
    [EndpointDescription("The deposits, the payouts, the in-kind transfers and the payers of the Custodial accounts of a Customer in the 365 days to today, beside the expected deposits of the approved due diligence record.")]
    public static async Task<Ok<AccountActivityDto>> GetCustomerAccountActivity(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerAccountActivityQuery(customerId)));
}
