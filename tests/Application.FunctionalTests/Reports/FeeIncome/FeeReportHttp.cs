using System.Globalization;
using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.FunctionalTests.Reports.FeeIncome;

/// <summary>Calls of the Fee Income Report tests (fee-income-report §10).</summary>
internal static class FeeReportHttp
{
    public static readonly Guid ReportId = Guid.Parse("5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa");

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

    public static Task<HttpResponseMessage> ScheduleAsync(string? accessToken, object parameters, string cron = "0 14 3 * *") =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new { reportId = ReportId, parameters, cron, isActive = true });
}
