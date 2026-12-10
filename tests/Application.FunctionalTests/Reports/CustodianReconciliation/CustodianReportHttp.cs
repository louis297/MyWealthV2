using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustodianReconciliation;

/// <summary>Calls of the Custodian Reconciliation Report tests (custodian-reconciliation-report §10).</summary>
internal static class CustodianReportHttp
{
    public static readonly Guid ReportId = Guid.Parse("8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb");

    public const string NoRun = "No custodian reconciliation has been run for this account.";

    /// <summary>The in-kind transfers world (100 ACME held, an active USD safekeeping account) with the report granted.</summary>
    public static async Task<TransferWorld> WorldAsync(
        string name = "North Advisory", string code = "north-advisory", bool granted = true, decimal holding = 100m)
    {
        var world = await TransferWorld.CreateAsync(name, code, holding);
        if (granted)
        {
            await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, ReportId);
        }

        return world;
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

    public static Task<HttpResponseMessage> ScheduleAsync(string? accessToken, object parameters, string cron = "30 17 * * *") =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new { reportId = ReportId, parameters, cron, isActive = true });

    /// <summary>"Run now" by the TenantAdmin of the world on <paramref name="safekeepingAccountId"/> (in-kind-transfers R58).</summary>
    public static async Task<Guid> RunAsync(TransferWorld world, Guid? safekeepingAccountId = null)
    {
        var response = await TransferHttp.Send(HttpMethod.Post, "/custodian-reconciliations", world.TenantAdmin,
            new { safekeepingAccountId = safekeepingAccountId ?? world.Safekeeping.PublicId });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await CustodialHttp.ReadIdAsync(response);
    }

    /// <summary>The run item of <c>GET /custodian-reconciliations/{id}</c>.</summary>
    public static async Task<JsonElement> ReadRunAsync(string accessToken, Guid runId)
    {
        var response = await TransferHttp.Send(HttpMethod.Get, $"/custodian-reconciliations/{runId}", accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static async Task DisableAccountAsync(int safekeepingAccountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.SafekeepingAccounts.IgnoreQueryFilters().SingleAsync(row => row.Id == safekeepingAccountId)).Disable();
        await db.SaveChangesAsync();
    }

    public static async Task<int> RunCountAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.CustodianReconciliations.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
    }

    /// <summary>The previous provider's bulk delivery of <paramref name="quantity"/> of <paramref name="symbol"/>, in the
    /// custodian's books but left out of the feed, so the positions cover a hand-bought holding.</summary>
    public static void Deliver(TransferWorld world, decimal quantity, string symbol = "ACME") =>
        TransferHttp.Feed.Omit(world.Safekeeping.AccountNumber, new MyWealthV2.Application.Custodian.CustodianFeedMovement(
            "bulk-" + Guid.NewGuid().ToString("N"), CustodyMovementDirection.In, CustodyMovementKind.Transfer, symbol, "USD", quantity,
            DateOnly.FromDateTime(DateTime.UtcNow)));
}
