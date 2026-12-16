using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Reports.FeeIncome;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister.RegisterReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;

/// <summary>Compliance-role R13, R17: in a Tenant that reserves compliance a TenantAdmin is refused the register and does
/// not find what was made of it before; a schedule keeps running.</summary>
[Parallelizable]
public class ReservedRegisterTests : TestBase
{
    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    [Test]
    public async Task ATenantAdminOfAReservingTenant_IsRefusedTheRegister_AndFindsNothingMadeBefore()
    {
        var world = await WorldAsync();
        await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, FeeReportHttp.ReportId);
        var admin = world.TenantAdmin.AccessToken;
        var execution = await QueueAsync(admin, new { });
        await FixedClockReportJob.ExecuteAsync(execution, DateTimeOffset.UtcNow);
        var schedule = await CreateScheduleAsync(admin);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        await ComplianceFixture.ReserveAsync(world.Tenant);

        (await RequestAsync(admin, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ScheduleAsync(admin, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Get($"/reports/executions/{execution}", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Get($"/reports/executions/{execution}/download", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Post, $"/reports/schedules/{schedule}/disable", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Body("/reports/executions", admin)).ShouldNotContain(execution.ToString());
        (await Body("/reports/schedules", admin)).ShouldNotContain(schedule.ToString());
        var reports = await Body("/reports", admin);
        reports.ShouldNotContain("due-diligence-register");
        reports.ShouldContain("fee-income");

        (await Get($"/reports/executions/{execution}/download", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Body("/reports/schedules", officer)).ShouldContain(schedule.ToString());
    }

    [Test]
    public async Task AScheduleATenantAdminMade_RunsAfterTheChange()
    {
        var world = await WorldAsync();
        var schedule = await CreateScheduleAsync(world.TenantAdmin.AccessToken);
        await ComplianceFixture.OfficerAsync(world.Tenant);
        await ComplianceFixture.ReserveAsync(world.Tenant);

        await FixedClockReportJob.RunScheduledAsync(schedule, new DateTimeOffset(2027, 7, 1, 2, 0, 0, TimeSpan.Zero));

        (await ScheduledExecutionsAsync(schedule)).ShouldHaveSingleItem();
    }

    private static Task<HttpResponseMessage> Get(string path, string token) => TenantHttp.Send(HttpMethod.Get, path, token);

    private static async Task<string> Body(string path, string token)
    {
        var response = await Get(path, token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        return content;
    }
}
