using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;

/// <summary>Calls of the Customer Statement tests (customer-statement §10).</summary>
internal static class StatementHttp
{
    public static readonly Guid ReportId = Guid.Parse("9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77");

    /// <summary>A SystemAdmin grants the statement to the Tenant.</summary>
    public static Task GrantAsync(Guid tenantId) => PerformanceReportHttp.GrantAsync(tenantId, ReportId);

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

    public static Task<HttpResponseMessage> ScheduleAsync(string? accessToken, object parameters, string cron = "0 9 3 1,4,7,10 *") =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new { reportId = ReportId, parameters, cron, isActive = true });
}
