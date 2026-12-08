using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;

/// <summary>Calls and rows of the performance report tests (performance-report §10).</summary>
internal static class PerformanceReportHttp
{
    public static readonly Guid ReportId = Guid.Parse("2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66");

    /// <summary>A SystemAdmin grants the report to the Tenant.</summary>
    public static async Task GrantAsync(Guid tenantId, Guid? reportId = null)
    {
        var system = await TenantHttp.SignInSystemAdmin();
        var response = await TenantHttp.Send(HttpMethod.Post, $"/tenants/{tenantId}/reports", system.AccessToken, new { reportId = reportId ?? ReportId });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    public static Task<HttpResponseMessage> RequestAsync(string? accessToken, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/request", accessToken, new { reportId = ReportId, parameters });

    /// <summary>The id of the execution the request queued, asserted 202.</summary>
    public static async Task<Guid> QueueAsync(string accessToken, object parameters)
    {
        var response = await RequestAsync(accessToken, parameters);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    public static async Task<Dictionary<string, string[]>> ErrorsAsync(string accessToken, object parameters) =>
        await CorporateActionHttp.ErrorsAsync(await RequestAsync(accessToken, parameters));

    public static async Task<(string TriggerKind, string Status, DateTimeOffset? AsOf, string Parameters, string? ResultKey, string? ErrorMessage)> ReadExecutionAsync(
        Guid executionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking().SingleAsync(execution => execution.PublicId == executionId);
        return (row.TriggerKind, row.Status, row.AsOf, row.ParametersJson, row.ResultStorageKey, row.ErrorMessage);
    }

    /// <summary>Report-batches R15: the stored kind of the failure of an execution.</summary>
    public static async Task<string?> ReadFailureKindAsync(Guid executionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(execution => execution.PublicId == executionId)
            .Select(execution => execution.FailureKind)
            .SingleAsync();
    }

    /// <summary>The last final day of the platform's clock (valuation-run R4).</summary>
    public static DateOnly LastFinalDay => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);
}
