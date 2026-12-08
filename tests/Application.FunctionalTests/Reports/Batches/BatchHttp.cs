using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Calls of the report batch tests (report-batches §10).</summary>
internal static class BatchHttp
{
    public static readonly Guid StatementId = Guid.Parse("9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77");

    public static readonly Guid PerformanceId = Guid.Parse("2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66");

    public static readonly Guid TransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    /// <summary>A SystemAdmin grants <paramref name="reportId"/> to the Tenant.</summary>
    public static Task GrantAsync(Guid tenantId, Guid reportId) => PerformanceReportHttp.GrantAsync(tenantId, reportId);

    public static Task<HttpResponseMessage> AutomaticReportsAsync(string? token, Guid customerId) =>
        TenantHttp.Send(HttpMethod.Get, $"/users/customers/{customerId}/automatic-reports", token);

    /// <summary>The automatic reports of a Customer, asserted 200, as <c>(reportId, reportName, enabled, chosen)</c>.</summary>
    public static async Task<List<(Guid ReportId, string ReportName, bool Enabled, bool Chosen)>> ReadAutomaticReportsAsync(
        string token, Guid customerId)
    {
        var response = await AutomaticReportsAsync(token, customerId);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.EnumerateArray()
            .Select(item => (
                item.GetProperty("reportId").GetGuid(),
                item.GetProperty("reportName").GetString()!,
                item.GetProperty("enabled").GetBoolean(),
                item.GetProperty("chosen").GetBoolean()))
            .ToList();
    }

    public static Task<HttpResponseMessage> SetAutomaticReportAsync(string? token, Guid customerId, Guid reportId, object body) =>
        TenantHttp.Send(HttpMethod.Put, $"/users/customers/{customerId}/automatic-reports/{reportId}", token, body);

    /// <summary>Turns <paramref name="reportId"/> on or off for the Customer, asserted 204.</summary>
    public static async Task TurnAsync(string token, Guid customerId, Guid reportId, bool enabled)
    {
        var response = await SetAutomaticReportAsync(token, customerId, reportId, new { enabled });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    public static Task<HttpResponseMessage> RequestBatchAsync(string? token, Guid reportId, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/batches", token, new { reportId, parameters });

    /// <summary>The id of the batch a request stored, asserted 202.</summary>
    public static async Task<Guid> QueueBatchAsync(string token, Guid reportId, object parameters)
    {
        var response = await RequestBatchAsync(token, reportId, parameters);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>The stored row of a batch.</summary>
    public static async Task<ReportBatch> ReadBatchAsync(Guid batchId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportBatches.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == batchId);
    }

    /// <summary>The internal id of a person.</summary>
    public static async Task<int> PersonIdAsync(string email)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().Where(row => row.Email == email).Select(row => row.Id).SingleAsync();
    }

    /// <summary>Disables a Customer in the store; a disabled Customer is still a Customer of the Tenant.</summary>
    public static async Task DisableAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Users] SET [Status] = {(int)UserStatus.Disabled} WHERE [PublicId] = {customerId}");
    }

    /// <summary>Sets the catalog row of a report; the database reset of each test restores the catalog.</summary>
    public static async Task SetCatalogAsync(Guid reportId, bool active, string triggers = """["manual","scheduled"]""")
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Reports] SET [IsActive] = {active}, [AllowedTriggers] = {triggers} WHERE [PublicId] = {reportId}");
    }
}
