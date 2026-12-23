using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.Commands.CreateReportSchedule;
using MyWealthV2.Application.Reports.Commands.DisableReportSchedule;
using MyWealthV2.Application.Reports.Commands.RequestReport;
using MyWealthV2.Application.Reports.Commands.RequestReportBatch;
using MyWealthV2.Application.Reports.Commands.RetryReportBatch;
using MyWealthV2.Application.Reports.Commands.RetryReportExecution;
using MyWealthV2.Application.Reports.Commands.UpdateReportCatalog;
using MyWealthV2.Application.Reports.Commands.UpdateReportSchedule;
using MyWealthV2.Application.Reports.Queries.DownloadReportResult;
using MyWealthV2.Application.Reports.Queries.GetReportExecution;
using MyWealthV2.Application.Reports.Queries.GetReportExecutions;
using MyWealthV2.Application.Reports.Queries.GetReportSchedules;
using MyWealthV2.Application.Reports.Queries.GetReportBatches;
using MyWealthV2.Application.Reports.Queries.GetReportCatalog;
using MyWealthV2.Application.Reports.Queries.GetReports;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Web.Infrastructure;

namespace MyWealthV2.Web.Endpoints;

public class Reports : IEndpointGroup
{
    public static string RoutePrefix => "/reports";

    private static readonly AuthorizationPolicy CreateReports = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(
            Policies.ReportsCustomerCreate,
            Policies.ReportsBookCreate,
            Policies.ReportsTenantCreate,
            Policies.DueDiligenceRegister))
        .Build();

    private static readonly AuthorizationPolicy ReadReports = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(
            Policies.ReportsCustomerRead,
            Policies.ReportsBookRead,
            Policies.ReportsTenantRead,
            Policies.DueDiligenceRegister,
            Policies.AdviceRead))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCatalog, "catalog").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPut(UpdateCatalog, "{id:guid}").RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapGet(GetReports).RequireAuthorization(ReadReports);
        groupBuilder.MapGet(GetSchedules, "schedules").RequireAuthorization(ReadReports);
        groupBuilder.MapPost(CreateSchedule, "schedules").RequireAuthorization(CreateReports);
        groupBuilder.MapPut(UpdateSchedule, "schedules/{id}").RequireAuthorization(CreateReports);
        groupBuilder.MapPost(DisableSchedule, "schedules/{id}/disable").RequireAuthorization(CreateReports);
        groupBuilder.MapPost(RequestReport, "request").RequireAuthorization(CreateReports);
        groupBuilder.MapPost(RequestBatch, "batches").RequireAuthorization(Policies.ReportsTenantCreate);
        groupBuilder.MapGet(GetBatches, "batches").RequireAuthorization(Policies.ReportsTenantRead);
        groupBuilder.MapGet(GetBatch, "batches/{id}").RequireAuthorization(Policies.ReportsTenantRead);
        groupBuilder.MapGet(GetBatchItems, "batches/{id}/items").RequireAuthorization(Policies.ReportsTenantRead);
        groupBuilder.MapPost(RetryBatch, "batches/{id}/retry").RequireAuthorization(Policies.ReportsTenantCreate);
        groupBuilder.MapPost(RetryExecution, "executions/{id}/retry").RequireAuthorization(Policies.ReportsTenantCreate);
        groupBuilder.MapGet(GetExecutions, "executions").RequireAuthorization(ReadReports);
        groupBuilder.MapGet(GetExecution, "executions/{id}").RequireAuthorization(ReadReports);
        groupBuilder.MapGet(DownloadReport, "executions/{id}/download").RequireAuthorization(ReadReports);
    }

    [EndpointSummary("List the platform report catalog")]
    [EndpointDescription("Returns every catalog row, including inactive, ordered by code. No grant field. SystemAdmin only.")]
    public static async Task<Ok<IReadOnlyList<PlatformReportDto>>> GetCatalog(ISender sender)
    {
        var result = await sender.Send(new GetReportCatalogQuery());
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Update a catalog report")]
    [EndpointDescription("Sets catalog IsActive and/or AllowedTriggers. IsActive false revokes every tenant grant and removes Hangfire jobs. Schedule and execution rows stay. SystemAdmin only.")]
    public static async Task<NoContent> UpdateCatalog(ISender sender, Guid id, UpdateReportCatalogCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List granted reports")]
    [EndpointDescription("Returns active reports granted to the caller's tenant. Optional scope is Customer or Book.")]
    public static async Task<Ok<IReadOnlyList<ReportCatalogDto>>> GetReports(
        ISender sender,
        string? scope = null)
    {
        var result = await sender.Send(new GetReportsQuery(scope));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("List report schedules")]
    [EndpointDescription("Returns the caller's tenant schedules for reports they can read. Optional scope is Customer or Book.")]
    public static async Task<Ok<IReadOnlyList<ReportScheduleDto>>> GetSchedules(
        ISender sender,
        string? scope = null,
        Guid? customerId = null,
        bool? everyCustomer = null)
    {
        var result = await sender.Send(new GetReportSchedulesQuery(scope, customerId, everyCustomer));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Create a report schedule")]
    [EndpointDescription("Creates a recurring schedule for a granted report and registers its Hangfire job.")]
    public static async Task<IResult> CreateSchedule(ISender sender, CreateReportScheduleCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/reports/schedules/{id}", new { id });
    }

    [EndpointSummary("Update a report schedule")]
    [EndpointDescription("Replaces a schedule's parameters, cron, and active flag, and updates its Hangfire job.")]
    public static async Task<NoContent> UpdateSchedule(
        ISender sender,
        Guid id,
        UpdateReportScheduleCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Disable a report schedule")]
    [EndpointDescription("Marks a schedule inactive and removes its Hangfire job. The row stays.")]
    public static async Task<NoContent> DisableSchedule(ISender sender, Guid id)
    {
        await sender.Send(new DisableReportScheduleCommand(id));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Request a report")]
    [EndpointDescription("Queues a manual report run. Returns the execution id.")]
    public static async Task<IResult> RequestReport(ISender sender, RequestReportCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Accepted($"/reports/executions/{id}", new { id });
    }

    [EndpointSummary("Request a report batch")]
    [EndpointDescription("Queues one Customer-scoped report for every Customer it is turned on for, with { from, to }. TenantAdmin only. Returns the batch id (report-batches R1, R4-R6).")]
    public static async Task<IResult> RequestBatch(ISender sender, RequestReportBatchCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Accepted($"/reports/batches/{id}", new { id });
    }

    [EndpointSummary("List report batches")]
    [EndpointDescription("Returns the batches of the caller's tenant, newest first, with their status and counts. Optional reportId. TenantAdmin only (report-batches R23).")]
    public static async Task<Ok<PagedList<ReportBatchDto>>> GetBatches(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        Guid? reportId = null)
    {
        var result = await sender.Send(new GetReportBatchesQuery(page, pageSize, reportId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get a report batch")]
    [EndpointDescription("Returns one batch of the caller's tenant in the shape of a list item (report-batches R24).")]
    public static async Task<Ok<ReportBatchDto>> GetBatch(ISender sender, Guid id)
    {
        var result = await sender.Send(new GetReportBatchQuery(id));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("List the items of a report batch")]
    [EndpointDescription("Returns the Customers of a batch by name, with the status of each one's execution and, for a refusal, its reason. Optional status (report-batches R25).")]
    public static async Task<Ok<PagedList<ReportBatchItemDto>>> GetBatchItems(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? status = null)
    {
        var result = await sender.Send(new GetReportBatchItemsQuery(id, page, pageSize, status));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Retry a report batch")]
    [EndpointDescription("Makes the failed reports of an ended batch again, as new executions, or starts again a batch whose start failed (report-batches R13).")]
    public static async Task<IResult> RetryBatch(ISender sender, Guid id)
    {
        await sender.Send(new RetryReportBatchCommand(id));
        return TypedResults.Accepted((string?)null);
    }

    [EndpointSummary("Make a failed report made by an event again")]
    [EndpointDescription("Queues a new execution with the snapshot and the event key of a failed execution of a report made by an event, triggered by the caller. The failed execution is not changed. TenantAdmin only.")]
    public static async Task<IResult> RetryExecution(ISender sender, Guid id)
    {
        var executionId = await sender.Send(new RetryReportExecutionCommand(id));
        return TypedResults.Accepted($"/reports/executions/{executionId}", new { id = executionId });
    }

    [EndpointSummary("List report executions")]
    [EndpointDescription("Returns a paged list of report executions the caller can read. Optional scope is Customer or Book. Optional reportId limits the page to one report.")]
    public static async Task<Ok<PagedList<ReportExecutionDto>>> GetExecutions(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        string? scope = null,
        Guid? reportId = null,
        Guid? customerId = null,
        string? triggerKind = null)
    {
        var result = await sender.Send(new GetReportExecutionsQuery(page, pageSize, scope, reportId, customerId, triggerKind));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get a report execution")]
    [EndpointDescription("Returns one report execution the caller can read, in the same shape as a list item. Used to poll a requested run.")]
    public static async Task<Ok<ReportExecutionDto>> GetExecution(ISender sender, Guid id)
    {
        var result = await sender.Send(new GetReportExecutionQuery(id));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Download a report result")]
    [EndpointDescription("Returns the PDF for a succeeded execution in the caller's scope.")]
    public static async Task<IResult> DownloadReport(ISender sender, Guid id)
    {
        var pdf = await sender.Send(new DownloadReportResultQuery(id));
        return Results.File(pdf.Content, "application/pdf");
    }
}
