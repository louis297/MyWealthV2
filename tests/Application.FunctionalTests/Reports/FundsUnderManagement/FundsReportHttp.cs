using System.Globalization;
using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement;

/// <summary>Calls of the Funds Under Management Report tests (funds-under-management-report §10).</summary>
internal static class FundsReportHttp
{
    public static readonly Guid ReportId = Guid.Parse("1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99");

    /// <summary>The last final day of the platform's clock (valuation-run R4).</summary>
    public static DateOnly LastFinal => ValuationRules.LastFinalDay(Valuations.ValuationHttp.Today);

    public static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static object Days(DateOnly from, DateOnly to) => new { from = Text(from), to = Text(to) };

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

    public static Task<HttpResponseMessage> ScheduleAsync(string? accessToken, object parameters, string cron = "0 9 3 * *") =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new { reportId = ReportId, parameters, cron, isActive = true });
}
