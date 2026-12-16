using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;

/// <summary>Calls of the Due Diligence Register tests (due-diligence-file-and-register §10).</summary>
internal static class RegisterReportHttp
{
    public static readonly Guid ReportId = Guid.Parse("4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc");

    /// <summary>The nominated-bank-accounts world with the report granted.</summary>
    public static async Task<NominatedWorld> WorldAsync(
        string name = "North Advisory", string code = "north-advisory", bool granted = true)
    {
        var world = await NominatedWorld.CreateAsync(name, code);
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

    public static Task<HttpResponseMessage> ScheduleAsync(string? accessToken, object parameters, string cron = "0 2 1 7 *") =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new { reportId = ReportId, parameters, cron, isActive = true });

    public static async Task<Guid> CreateScheduleAsync(string accessToken, string cron = "0 2 1 7 *")
    {
        var response = await ScheduleAsync(accessToken, new { }, cron);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    public static async Task<List<Guid>> ScheduledExecutionsAsync(Guid schedulePublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var schedule = await db.ReportSchedules.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == schedulePublicId);
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ScheduleId == schedule.Id)
            .Select(row => row.PublicId)
            .ToListAsync();
    }
}
