using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.CustodianReconciliation.CustodianReportHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement.GenerateFundsUnderManagementReportTests;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustodianReconciliation;

/// <summary>Custodian-reconciliation-report R5–R7: a schedule of the report, and its runs.</summary>
[Parallelizable]
public class ScheduleCustodianReconciliationReportTests : TestBase
{
    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    [Test]
    public async Task ATenantAdmin_SchedulesTheAccount_AndEveryTenantAdminSeesIt_EditsIt_AndDisablesIt()
    {
        var world = await WorldAsync();
        var account = world.Safekeeping.PublicId;

        var scheduleId = await CreateAsync(world.TenantAdmin, account);

        var item = await ListedAsync(world.SecondTenantAdmin, scheduleId);
        item.GetProperty("reportId").GetGuid().ShouldBe(ReportId);
        item.GetProperty("parameters").GetRawText().ShouldBe($$"""{"safekeepingAccountId":"{{account}}"}""");
        item.GetProperty("cron").GetString().ShouldBe("30 17 * * *");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.ShouldBe([(scheduleId, "30 17 * * *")]);

        var updated = await TenantHttp.Send(HttpMethod.Put, $"/reports/schedules/{scheduleId}", world.SecondTenantAdmin, new
        {
            reportId = ReportId,
            parameters = new { safekeepingAccountId = account },
            cron = "45 17 * * *",
            isActive = true,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent, await updated.Content.ReadAsStringAsync());
        (await TenantHttp.Send(HttpMethod.Post, $"/reports/schedules/{scheduleId}/disable", world.TenantAdmin)).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        (await ListedAsync(world.TenantAdmin, scheduleId)).GetProperty("isActive").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task EachBadScheduleParameter_Is400WithItsMessage_AndAnAccountOfAnotherTenant404()
    {
        var north = await WorldAsync();
        var south = await WorldAsync("South Advisory", "south-advisory");
        var run = await RunAsync(north);
        async Task<Dictionary<string, string[]>> ErrorsAsync(object parameters) =>
            await CorporateActionHttp.ErrorsAsync(await ScheduleAsync(north.TenantAdmin, parameters));

        (await ErrorsAsync(new { safekeepingAccountId = north.Safekeeping.PublicId, reconciliationId = run }))
            .ShouldBeError("reconciliationId", "A schedule prints the newest run and takes no reconciliationId.");
        (await ErrorsAsync(new { })).ShouldBeError("safekeepingAccountId", "safekeepingAccountId is required.");
        (await ErrorsAsync(new { safekeepingAccountId = north.Safekeeping.PublicId, period = "LastMonth" }))
            .ShouldBeError("parameters", "parameters are not valid.");
        (await ScheduleAsync(north.TenantAdmin, new { safekeepingAccountId = south.Safekeeping.PublicId })).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await ScheduleAsync(north.TenantAdmin, new { safekeepingAccountId = Guid.NewGuid() })).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.ShouldBeEmpty();
    }

    /// <summary>R7: a schedule may be made before the first run; its run with no run is a refusal, and after a run it
    /// prints it.</summary>
    [Test]
    public async Task AScheduleBeforeTheFirstRun_IsStored_ItsRunIsRefused_AndAfterARunItSucceeds()
    {
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world.TenantAdmin, world.Safekeeping.PublicId);
        var now = DateTimeOffset.UtcNow;

        await FixedClockReportJob.RunScheduledAsync(scheduleId, now);
        var refused = (await ScheduledExecutionsAsync(scheduleId)).Single();
        await FixedClockReportJob.ExecuteAsync(refused, now);

        var row = await PerformanceReportHttp.ReadExecutionAsync(refused);
        (row.TriggerKind, row.Status, row.ResultKey, row.ErrorMessage).ShouldBe(("Scheduled", "Failed", null, NoRun));
        row.Parameters.ShouldBe($$"""{"safekeepingAccountId":"{{world.Safekeeping.PublicId}}"}""");
        (await PerformanceReportHttp.ReadFailureKindAsync(refused)).ShouldBe("Refused");
        File.Exists(PathOf(world.Tenant.PublicId, refused)).ShouldBeFalse();

        var runId = await RunAsync(world);
        await FixedClockReportJob.RunScheduledAsync(scheduleId, now);
        var printed = (await ScheduledExecutionsAsync(scheduleId)).Single(id => id != refused);
        await FixedClockReportJob.ExecuteAsync(printed, now);

        (await PerformanceReportHttp.ReadExecutionAsync(printed)).Status.ShouldBe("Succeeded");
        Text(await ReadFileAsync(world.Tenant.PublicId, printed)).ShouldContain($"Run id: {runId}");
    }

    /// <summary>R5, R12: a schedule of a disabled account goes on printing its last run, and says so.</summary>
    [Test]
    public async Task AScheduleOfADisabledAccount_PrintsItsLastRun_WithTheLineOfADayWithNoRun()
    {
        var world = await WorldAsync();
        var runId = await RunAsync(world);
        var scheduleId = await CreateAsync(world.TenantAdmin, world.Safekeeping.PublicId);
        await DisableAccountAsync(world.Safekeeping.Id);
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, tomorrow);
        var executionId = (await ScheduledExecutionsAsync(scheduleId)).Single();
        await FixedClockReportJob.ExecuteAsync(executionId, tomorrow);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain($"Run id: {runId}");
        text.ShouldContain("USD (inactive)");
        text.ShouldContain($"No reconciliation of this account was run on {tomorrow.UtcDateTime:yyyy-MM-dd}. This is the newest run.");
    }

    private static async Task<Guid> CreateAsync(string token, Guid safekeepingAccountId)
    {
        var response = await ScheduleAsync(token, new { safekeepingAccountId });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> ListedAsync(string token, Guid scheduleId)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules?scope=Tenant", token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == scheduleId).Clone();
    }

    private static async Task<List<Guid>> ScheduledExecutionsAsync(Guid schedulePublicId)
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
