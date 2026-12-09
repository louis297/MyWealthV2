using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.Reports;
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

    public static readonly Guid AdviserBalancesId = Guid.Parse("5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22");

    public static readonly Guid TradeConfirmationId = Guid.Parse("6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88");

    public static async Task<Guid> TenantPublicIdAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Tenants.AsNoTracking().Where(row => row.Id == tenantId).Select(row => row.PublicId).SingleAsync();
    }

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

    public static Task<HttpResponseMessage> GetAsync(string? token, string path) => TenantHttp.Send(HttpMethod.Get, path, token);

    /// <summary>The JSON of a read, asserted 200.</summary>
    public static async Task<JsonElement> ReadAsync(string token, string path)
    {
        var response = await GetAsync(token, path);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    /// <summary>The status and the five counts of a batch item of <c>GET /reports/batches</c>.</summary>
    public static (string Status, int Customers, int Queued, int Running, int Succeeded, int Failed) Counts(JsonElement batch) =>
        (batch.GetProperty("status").GetString()!, batch.GetProperty("customers").GetInt32(), batch.GetProperty("queued").GetInt32(),
            batch.GetProperty("running").GetInt32(), batch.GetProperty("succeeded").GetInt32(), batch.GetProperty("failed").GetInt32());

    public static Task<HttpResponseMessage> RetryAsync(string? token, Guid batchId) =>
        TenantHttp.Send(HttpMethod.Post, $"/reports/batches/{batchId}/retry", token);

    /// <summary>Sets the stored status of an execution, as a job in progress would leave it.</summary>
    public static async Task SetExecutionStatusAsync(Guid executionId, string status)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [ReportExecutions] SET [Status] = {status}, [FailureKind] = NULL WHERE [PublicId] = {executionId};
            """);
    }

    /// <summary>Stores a batch as a request or a schedule run would, without its job.</summary>
    public static async Task<Guid> StoreBatchAsync(
        int tenantId, Guid reportId, string parametersJson, int? personId, int? scheduleId = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var report = await db.Reports.AsNoTracking().SingleAsync(row => row.PublicId == reportId);
        var batch = ReportBatch.Queue(tenantId, report.Id, scheduleId is null ? "Manual" : "Scheduled", parametersJson, personId, scheduleId);
        batch.CreatedBy = "test";
        db.ReportBatches.Add(batch);
        await db.SaveChangesAsync();
        return batch.PublicId;
    }

    /// <summary>Runs the job of a batch, its reports generated on the moment <paramref name="utcNow"/>.</summary>
    public static async Task RunBatchAsync(Guid batchId, DateTimeOffset utcNow)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        var job = FixedClockReportJob.Create(scope.ServiceProvider, utcNow);
        await ActivatorUtilities.CreateInstance<ReportBatchRunner>(scope.ServiceProvider, job).RunAsync(batchId);
    }

    /// <summary>The items of a batch with their execution, in the order the Customers were created.</summary>
    public static async Task<List<BatchItemRow>> ItemsAsync(Guid batchId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await (
            from batch in db.ReportBatches.IgnoreQueryFilters()
            join item in db.ReportBatchItems.IgnoreQueryFilters() on batch.Id equals item.BatchId
            join execution in db.ReportExecutions.IgnoreQueryFilters() on item.ExecutionId equals execution.Id
            join customer in db.DomainUsers.IgnoreQueryFilters() on item.CustomerId equals customer.Id
            where batch.PublicId == batchId
            orderby customer.Created, customer.Id
            select new BatchItemRow(
                customer.PublicId, execution.PublicId, execution.TriggerKind, execution.Status, execution.ParametersJson,
                execution.TriggeredByUserId, execution.ScheduleId, execution.AsOf, execution.ResultStorageKey,
                execution.ErrorMessage, execution.FailureKind, execution.CreatedBy, execution.LastModified))
            .ToListAsync();
    }

    /// <summary>The number of executions of a Tenant.</summary>
    public static async Task<int> ExecutionCountAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportExecutions.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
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

/// <summary>An item of a batch and the execution it names now.</summary>
internal sealed record BatchItemRow(
    Guid CustomerId,
    Guid ExecutionId,
    string TriggerKind,
    string Status,
    string Parameters,
    int? TriggeredByUserId,
    int? ScheduleId,
    DateTimeOffset? AsOf,
    string? ResultKey,
    string? ErrorMessage,
    string? FailureKind,
    string? CreatedBy,
    DateTimeOffset LastModified);
