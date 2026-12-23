using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Reports.FeeIncome;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister.RegisterReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;

/// <summary>Compliance-role R13: the Due Diligence Register takes <c>due-diligence.register</c>; an officer requests,
/// schedules, lists and downloads it and sees no other report.</summary>
[Parallelizable]
public class RegisterPermissionTests : TestBase
{
    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    [Test]
    public async Task AnOfficer_SeesTheRegister_AndNoOtherReport()
    {
        var world = await WorldAsync();
        await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, FeeReportHttp.ReportId);
        await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, PerformanceReportHttp.ReportId);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        (await Codes("/reports", officer)).ShouldBe(["due-diligence-register"]);
        (await Codes("/reports?scope=Tenant", officer)).ShouldBe(["due-diligence-register"]);
        (await Codes("/reports?scope=Customer", officer)).ShouldBeEmpty("no report of a Customer that names advice.read is granted");
        (await Get("/reports?scope=Book", officer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Codes("/reports", world.TenantAdmin.AccessToken)).ShouldBe(
            ["customer-performance", "due-diligence-register", "fee-income"], ignoreOrder: true);
        (await Codes("/reports", world.AdviserToken.AccessToken)).ShouldBe(["customer-performance"]);
    }

    [Test]
    public async Task AnOfficer_RequestsTheRegister_ReadsAndDownloadsIt_AndATenantAdminSeesItToo()
    {
        var world = await WorldAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        var execution = await QueueAsync(officer, new { });
        await FixedClockReportJob.ExecuteAsync(execution, DateTimeOffset.UtcNow);

        (await Ids("/reports/executions", officer)).ShouldBe([execution]);
        (await Get($"/reports/executions/{execution}", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var download = await Get($"/reports/executions/{execution}/download", officer);
        download.StatusCode.ShouldBe(HttpStatusCode.OK);
        download.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");

        (await Ids("/reports/executions", world.TenantAdmin.AccessToken)).ShouldContain(execution);
        (await Get($"/reports/executions/{execution}/download", world.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AnOfficer_SeesNoExecutionOfAnotherReport()
    {
        var world = await WorldAsync();
        await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, FeeReportHttp.ReportId);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var fees = await FeeReportHttp.QueueAsync(world.TenantAdmin.AccessToken, FeeReportHttp.Days(FeeReportHttp.LastFinal.AddDays(-30), FeeReportHttp.LastFinal));

        (await Ids("/reports/executions", officer)).ShouldNotContain(fees);
        (await Get($"/reports/executions/{fees}", officer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AnOfficer_SchedulesTheRegister_ListsChangesAndDisablesTheSchedule()
    {
        var world = await WorldAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        var schedule = await CreateScheduleAsync(officer);

        (await Ids("/reports/schedules", officer, items: false)).ShouldBe([schedule]);
        (await Ids("/reports/schedules", world.TenantAdmin.AccessToken, items: false)).ShouldContain(schedule);
        var rowVersion = (await Items("/reports/schedules", officer)).Single().GetProperty("rowVersion").GetString();
        (await TenantHttp.Send(HttpMethod.Put, $"/reports/schedules/{schedule}", officer,
            new { reportId = ReportId, parameters = new { }, cron = "0 3 1 7 *", isActive = true, rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantHttp.Send(HttpMethod.Post, $"/reports/schedules/{schedule}/disable", officer))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static Task<HttpResponseMessage> Get(string path, string token) => TenantHttp.Send(HttpMethod.Get, path, token);

    private static async Task<JsonElement[]> Items(string path, string token, bool items = false)
    {
        var response = await Get(path, token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        var root = json.RootElement.ValueKind == JsonValueKind.Array ? json.RootElement : json.RootElement.GetProperty("items");
        return root.EnumerateArray().Select(item => item.Clone()).ToArray();
    }

    private static async Task<string[]> Codes(string path, string token) =>
        (await Items(path, token)).Select(item => item.GetProperty("code").GetString()!).ToArray();

    private static async Task<Guid[]> Ids(string path, string token, bool items = true) =>
        (await Items(path, token, items)).Select(item => item.GetProperty("id").GetGuid()).ToArray();
}
