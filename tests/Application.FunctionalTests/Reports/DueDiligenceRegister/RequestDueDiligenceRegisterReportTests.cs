using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister.RegisterReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;

/// <summary>Due-diligence-file-and-register R32 to R35: a request and a schedule of the Due Diligence Register.</summary>
[Parallelizable]
public class RequestDueDiligenceRegisterReportTests : TestBase
{
    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    [Test]
    public async Task WithoutBearer_Is401WithoutRedirect()
    {
        var response = await RequestAsync(null, new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task ATenantAdmin_Queues_WithAnEmptySnapshot_OrWithTo_AndNoAsOf()
    {
        var world = await WorldAsync();

        var yesterday = await QueueAsync(world.TenantAdmin.AccessToken, new { });
        var named = await QueueAsync(world.SecondTenantAdmin.AccessToken, new { to = "2026-06-30" });
        var today = await QueueAsync(world.TenantAdmin.AccessToken, new { to = Today });

        var row = await PerformanceReportHttp.ReadExecutionAsync(yesterday);
        (row.TriggerKind, row.Status, row.AsOf).ShouldBe(("Manual", "Queued", (DateTimeOffset?)null));
        row.Parameters.ShouldBe("{}");
        (await PerformanceReportHttp.ReadExecutionAsync(named)).Parameters.ShouldBe("""{"to":"2026-06-30"}""");
        (await PerformanceReportHttp.ReadExecutionAsync(today)).Parameters.ShouldBe($$"""{"to":"{{Today}}"}""");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued.ShouldBe([yesterday, named, today]);
    }

    [Test]
    public async Task EachBadParameter_Is400WithItsMessage()
    {
        var world = await WorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var tomorrow = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");

        (await ErrorsAsync(admin, new { to = tomorrow })).ShouldBeError("to", "to must be a day from 2000-01-01 to the current day.");
        (await ErrorsAsync(admin, new { to = "1999-12-31" })).ShouldBeError("to", "to must be a day from 2000-01-01 to the current day.");
        (await ErrorsAsync(admin, new { to = "June" })).ShouldBeError("to", "to must be a day from 2000-01-01 to the current day.");
        (await ErrorsAsync(admin, new { to = 2027 })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(admin, new { from = "2026-07-01", to = "2027-06-30" })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(admin, new { period = "LastYear" })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(admin, new { tenantId = world.Tenant.PublicId })).ShouldBeError("parameters", "parameters are not valid.");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued.ShouldBeEmpty();
    }

    [Test]
    public async Task AnAdviserACustomerAndASystemAdmin_Are403_OnARequestASchedulesAndTheExecutions()
    {
        var world = await WorldAsync();
        var system = await TenantHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.CustomerToken.AccessToken, system.AccessToken })
        {
            (await RequestAsync(token, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await ScheduleAsync(token, new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await TenantHttp.Send(HttpMethod.Get, "/reports/executions?scope=Tenant", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task AReportNotGranted_Is404()
    {
        var world = await WorldAsync(granted: false);

        (await RequestAsync(world.TenantAdmin.AccessToken, new { })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ScheduleAsync(world.TenantAdmin.AccessToken, new { })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ASchedule_TakesAnEmptyObject_IsSeenByEveryTenantAdmin_AndItsRunHasTheEmptySnapshot()
    {
        var world = await WorldAsync();

        var scheduleId = await CreateScheduleAsync(world.TenantAdmin.AccessToken);

        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules?scope=Tenant", world.SecondTenantAdmin.AccessToken);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var item = json.RootElement.EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == scheduleId);
        item.GetProperty("parameters").GetRawText().ShouldBe("{}");
        item.GetProperty("cron").GetString().ShouldBe("0 2 1 7 *");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.ShouldBe([(scheduleId, "0 2 1 7 *")]);

        await Reports.FixedClockReportJob.RunScheduledAsync(scheduleId, new DateTimeOffset(2027, 7, 1, 2, 0, 0, TimeSpan.Zero));

        var execution = (await ScheduledExecutionsAsync(scheduleId)).ShouldHaveSingleItem();
        (await PerformanceReportHttp.ReadExecutionAsync(execution)).Parameters.ShouldBe("{}");
    }

    [Test]
    public async Task AScheduleWithTo_OrAnotherField_IsRefused_AndNothingIsScheduled()
    {
        var world = await WorldAsync();
        async Task<Dictionary<string, string[]>> ErrorsOfScheduleAsync(object parameters) =>
            await CorporateActions.CorporateActionHttp.ErrorsAsync(await ScheduleAsync(world.TenantAdmin.AccessToken, parameters));

        (await ErrorsOfScheduleAsync(new { to = "2027-06-30" }))
            .ShouldBeError("to", "A schedule counts the year that ends on the day before each run and takes no to.");
        (await ErrorsOfScheduleAsync(new { period = "LastYear" })).ShouldBeError("parameters", "parameters are not valid.");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.ShouldBeEmpty();
    }
}
