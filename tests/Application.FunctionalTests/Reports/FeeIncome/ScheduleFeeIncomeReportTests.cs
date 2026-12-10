using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Fees;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.FeeIncome.FeeReportHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement.GenerateFundsUnderManagementReportTests;

namespace MyWealthV2.Application.FunctionalTests.Reports.FeeIncome;

/// <summary>Fee-income-report R26, R27: a schedule of the report with a schedule period, and its runs with a fixed clock
/// in the world of §1.1.</summary>
[Parallelizable]
public class ScheduleFeeIncomeReportTests : TestBase
{
    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    private static DateTimeOffset At(int year, int month, int day) => new(year, month, day, 14, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task ATenantAdmin_SchedulesThePeriod_AndSeesItInTheListOfTheTenant()
    {
        var (tenant, adviser, _, tokens) = await AccountHttp.SignInTenantAdmin();
        await PerformanceReportHttp.GrantAsync(tenant.PublicId, ReportId);

        var scheduleId = await CreateAsync(tokens.AccessToken, "LastQuarter");

        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules?scope=Tenant", tokens.AccessToken);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var item = json.RootElement.EnumerateArray().Where(row => row.GetProperty("id").GetGuid() == scheduleId).ShouldHaveSingleItem();
        item.GetProperty("reportId").GetGuid().ShouldBe(ReportId);
        item.GetProperty("parameters").GetRawText().ShouldBe("""{"period":"LastQuarter"}""");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.Select(row => row.ScheduleId).ShouldBe([scheduleId]);

        var adviserToken = (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken;
        (await ScheduleAsync(adviserToken, new { period = "LastMonth" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task EachBadScheduleParameter_Is400WithItsMessage()
    {
        var (tenant, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        await PerformanceReportHttp.GrantAsync(tenant.PublicId, ReportId);
        async Task<Dictionary<string, string[]>> ErrorsAsync(object parameters) =>
            await CorporateActionHttp.ErrorsAsync(await ScheduleAsync(tokens.AccessToken, parameters));

        (await ErrorsAsync(new { })).ShouldBeError("period", "period is required.");
        (await ErrorsAsync(new { period = "LastMonth", from = "2026-06-01", to = "2026-06-30" }))
            .ShouldBeError("period", "A schedule of this report takes period, not from and to.");
        (await ErrorsAsync(new { period = "Monthly" })).ShouldBeError("period", "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.ShouldBeEmpty();
    }

    [Test]
    public async Task ARunOnTheThird_HasTheDatesOfTheMonth_IsScheduled_AndSucceeds()
    {
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world.Token, "LastMonth");
        var runAt = At(2026, 10, 3);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var executionId = await ScheduledExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(executionId, runAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.TriggerKind, row.AsOf, row.Parameters).ShouldBe(("Scheduled", null, """{"from":"2026-09-01","to":"2026-09-30"}"""));
        row.Status.ShouldBe("Succeeded", row.ErrorMessage);
        var text = Text(await ReadFileAsync(world.Tenant.PublicId, executionId));
        text.ShouldContain("Period: 2026-09-01 to 2026-09-30 (30 days)");
    }

    [Test]
    public async Task ARunBeforeItsPeriodIsFinal_IsFailed_WithItsMessage_AndNoFile()
    {
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world.Token, "LastMonth");
        var runAt = At(2026, 10, 1);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var executionId = await ScheduledExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(executionId, runAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Parameters, row.Status, row.ResultKey).ShouldBe(("""{"from":"2026-09-01","to":"2026-09-30"}""", "Failed", null));
        row.ErrorMessage.ShouldBe("to must be on or before 2026-09-29, the last day whose prices are final.");
        (await PerformanceReportHttp.ReadFailureKindAsync(executionId)).ShouldBe("Refused");
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    /// <summary>R27: a run on the 3rd before the advisory fee run of the 2nd has ended is Failed and not tried again.</summary>
    [Test]
    public async Task ARunBeforeItsPeriodIsAccrued_IsFailed_WithItsMessage_AndNoFile()
    {
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world.Token, "LastMonth");
        await ReopenAdvisoryFeeRunsAsync(world.Tenant.Id);
        var runAt = At(2026, 10, 3);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var executionId = await ScheduledExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(executionId, runAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey, row.ErrorMessage).ShouldBe(("Failed", null, "The advisory fee of the firm is not accrued through 2026-09-30 yet."));
        File.Exists(PathOf(world.Tenant.PublicId, executionId)).ShouldBeFalse();
    }

    private static async Task<FeeIncomeWorld> WorldAsync()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        await PerformanceReportHttp.GrantAsync(world.Tenant.PublicId, ReportId);
        return world;
    }

    private static async Task ReopenAdvisoryFeeRunsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [AdvisoryFeeRuns] SET [CompletedAt] = NULL WHERE [TenantId] = {tenantId}");
    }

    private static async Task<Guid> CreateAsync(string token, string period)
    {
        var response = await ScheduleAsync(token, new { period });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> ScheduledExecutionAsync(Guid schedulePublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var schedule = await db.ReportSchedules.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == schedulePublicId);
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ScheduleId == schedule.Id)
            .Select(row => row.PublicId)
            .SingleAsync();
    }
}
