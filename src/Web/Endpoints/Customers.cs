using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.NetWorth.Queries.GetCustomerNetWorth;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Performance.Queries.GetCustomerPerformance;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.Commands.SetCustomerAutomaticReport;
using MyWealthV2.Application.Reports.Queries.GetCustomerAutomaticReports;
using MyWealthV2.Application.TaxYears;
using MyWealthV2.Application.TaxYears.Queries.GetCustomerTaxYear;
using MyWealthV2.Application.Users;
using MyWealthV2.Application.Users.Commands.CreateCustomer;
using MyWealthV2.Application.Users.Commands.DisableCustomer;
using MyWealthV2.Application.Users.Commands.EnableCustomer;
using MyWealthV2.Application.Users.Commands.UpdateCustomer;
using MyWealthV2.Application.Users.Queries.GetCustomerById;
using MyWealthV2.Application.Users.Queries.GetCustomers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyWealthV2.Web.Endpoints;

public class Customers : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn))
        .Build();

    // Compliance-role R10: the two reads also take due-diligence.manage; the writes do not.
    private static readonly AuthorizationPolicy Read = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(
            Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomers).RequireAuthorization(Read);
        groupBuilder.MapGet(GetCustomer, "{id}").RequireAuthorization(Read);
        groupBuilder.MapGet(GetCustomerNetWorth, "{id}/net-worth").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetCustomerTaxYear, "{id}/tax-years/{taxYear}").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetCustomerPerformance, "{id}/performance").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapPost(CreateCustomer).RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPut(UpdateCustomer, "{id}").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(DisableCustomer, "{id}/disable").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPost(EnableCustomer, "{id}/enable").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapGet(GetCustomerAutomaticReports, "{id}/automatic-reports").RequireAuthorization(Policies.ReportsCustomerRead);
        groupBuilder.MapPut(SetCustomerAutomaticReport, "{id}/automatic-reports/{reportId}")
            .RequireAuthorization(Policies.ReportsTenantCreate);
    }

    [EndpointSummary("List a customer's automatic reports")]
    [EndpointDescription("Returns each active, granted report that takes a batch, ordered by name, with whether it is on for the Customer and whether a choice is stored (report-batches R32).")]
    public static async Task<Ok<IReadOnlyList<CustomerAutomaticReportDto>>> GetCustomerAutomaticReports(ISender sender, Guid id)
    {
        var items = await sender.Send(new GetCustomerAutomaticReportsQuery(id));
        return TypedResults.Ok(items);
    }

    [EndpointSummary("Turn an automatic report on or off for a customer")]
    [EndpointDescription("Stores the choice { enabled } of one report for one Customer. TenantAdmin only (report-batches R32).")]
    public static async Task<NoContent> SetCustomerAutomaticReport(
        ISender sender,
        Guid id,
        Guid reportId,
        SetCustomerAutomaticReportCommand command)
    {
        command.CustomerId = id;
        command.ReportId = reportId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List customers")]
    [EndpointDescription("Returns a paged list of Customers. TenantAdmin sees the tenant; Adviser sees assigned only.")]
    public static async Task<Ok<PagedList<CustomerDto>>> GetCustomers(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        string? enabledOnly = null,
        string? search = null,
        Guid? adviserId = null,
        string? dueDiligenceStatus = null,
        string? restricted = null,
        string? dueDiligenceSubmissionStatus = null,
        string? reviewDue = null)
    {
        var result = await sender.Send(new GetCustomersQuery(
            page, pageSize, enabledOnly, search, adviserId, dueDiligenceStatus, restricted, dueDiligenceSubmissionStatus, reviewDue));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get a customer")]
    [EndpointDescription("Returns one Customer by PublicId. TenantAdmin or the assigned Adviser.")]
    public static async Task<Ok<CustomerDto>> GetCustomer(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetCustomerByIdQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Get a customer’s current net worth")]
    [EndpointDescription("Returns the current per-currency net worth for one Customer. Open accounts only.")]
    public static async Task<Ok<NetWorthDto>> GetCustomerNetWorth(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetCustomerNetWorthQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Get a customer’s tax year")]
    [EndpointDescription("Returns, per Instrument, the opening and closing quantity and NZD value of one ended tax year and the tax events between them.")]
    public static async Task<Ok<CustomerTaxYearDto>> GetCustomerTaxYear(ISender sender, Guid id, string taxYear)
    {
        var item = await sender.Send(new GetCustomerTaxYearQuery(id, taxYear));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Get the performance of a customer")]
    [EndpointDescription("Returns the time-weighted and the money-weighted return of all Custodial accounts of one Customer over a period of days, net and gross of the advisory fee, in the Tenant's reporting currency, with the return of each account, the flows and the days.")]
    public static async Task<Ok<CustomerPerformanceDto>> GetCustomerPerformance(ISender sender, Guid id, string? from = null, string? to = null) =>
        TypedResults.Ok(await sender.Send(new GetCustomerPerformanceQuery(id, from, to)));

    [EndpointSummary("Create a customer")]
    [EndpointDescription("Creates a Customer with a password in the current tenant. TenantAdmin or assigned Adviser.")]
    public static async Task<Created<CreatedCustomerDto>> CreateCustomer(
        ISender sender,
        CreateCustomerCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/users/customers/{id}", new CreatedCustomerDto(id));
    }

    [EndpointSummary("Update a customer")]
    [EndpointDescription("Renames a Customer. TenantAdmin may also reassign adviserId.")]
    public static async Task<NoContent> UpdateCustomer(
        ISender sender,
        Guid id,
        UpdateCustomerCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Disable a customer")]
    [EndpointDescription("Disables a Customer. Idempotent. Phase 1 has no account guard.")]
    public static async Task<NoContent> DisableCustomer(
        ISender sender,
        Guid id,
        DisableCustomerCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Enable a customer")]
    [EndpointDescription("Re-enables a Customer. Idempotent. TenantAdmin or the assigned Adviser.")]
    public static async Task<NoContent> EnableCustomer(
        ISender sender,
        Guid id,
        EnableCustomerCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
