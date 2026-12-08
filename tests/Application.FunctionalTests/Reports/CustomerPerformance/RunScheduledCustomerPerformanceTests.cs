using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance.PerformanceReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;

/// <summary>Report-schedule-period R17, R20, R21, R24 (§1.1, examples 2 and 3): runs of a Performance Report schedule
/// with a fixed clock, in the world of customer-performance §1.1, valued from 15 June to 5 July 2026.</summary>
[Parallelizable]
public class RunScheduledCustomerPerformanceTests : TestBase
{
    [SetUp]
    public void ClearScheduler()
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();
    }

    [Test]
    public async Task ARunOnTheThird_StoresTheDatesOfTheMonth_AndSucceeds_LikeARequestByHand()
    {
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world, "LastMonth");
        var runAt = At(2026, 7, 3);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var executionId = await ScheduledExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(executionId, runAt);

        var row = await ReadExecutionAsync(executionId);
        (row.TriggerKind, row.AsOf).ShouldBe(("Scheduled", null));
        row.Parameters.ShouldBe($$"""{"customerId":"{{world.Customer.PublicId}}","from":"2026-06-01","to":"2026-06-30"}""");
        row.Status.ShouldBe("Succeeded", row.ErrorMessage);
        row.ResultKey.ShouldBe($"{world.Tenant.PublicId:D}/{executionId:D}.pdf");

        var byHand = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId, from = "2026-06-01", to = "2026-06-30" });
        (await ReadExecutionAsync(byHand)).Parameters.ShouldBe(row.Parameters);
    }

    [Test]
    public async Task ARunOnTheFirst_IsFailed_WithTheMessageOfTheLastFinalDay_AndNoFile()
    {
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world, "LastMonth");
        var runAt = At(2026, 7, 1);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var executionId = await ScheduledExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(executionId, runAt);

        var row = await ReadExecutionAsync(executionId);
        row.Parameters.ShouldBe($$"""{"customerId":"{{world.Customer.PublicId}}","from":"2026-06-01","to":"2026-06-30"}""");
        (row.Status, row.ResultKey).ShouldBe(("Failed", null));
        row.ErrorMessage.ShouldBe("to must be on or before 2026-06-29, the last day whose prices are final.");
        File.Exists(Path.Combine(ReportStoragePaths.Root, world.Tenant.PublicId.ToString("D"), $"{executionId:D}.pdf"))
            .ShouldBeFalse();
    }

    [Test]
    public async Task ARunOfAPeriodTheCustomerIsNotValuedThrough_IsFailed_WithTheMessageOfTheRead()
    {
        // The world is valued through 5 July 2026, so July cannot be read on 3 August.
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world, "LastMonth");
        var runAt = At(2026, 8, 3);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var executionId = await ScheduledExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(executionId, runAt);

        var row = await ReadExecutionAsync(executionId);
        row.Parameters.ShouldBe($$"""{"customerId":"{{world.Customer.PublicId}}","from":"2026-07-01","to":"2026-07-31"}""");
        (row.Status, row.ResultKey).ShouldBe(("Failed", null));
        row.ErrorMessage.ShouldBe("A return can be read only up to the last day the Customer is valued for.");
        (await ReadFailureKindAsync(executionId)).ShouldBe("Refused");
    }

    [Test]
    public async Task TheCustomer_FindsTheScheduledExecution_WithItsTwoDates()
    {
        var world = await WorldAsync();
        var scheduleId = await CreateAsync(world, "LastQuarter");

        await FixedClockReportJob.RunScheduledAsync(scheduleId, At(2026, 7, 3));

        var customer = (await TestApp.IssueAccessTokenAsync(world.Customer)).AccessToken;
        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/executions?scope=Customer", customer);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var item = json.RootElement.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("triggerKind").GetString().ShouldBe("Scheduled");
        item.GetProperty("reportId").GetGuid().ShouldBe(ReportId);
        item.GetProperty("parameters").GetRawText()
            .ShouldBe($$"""{"customerId":"{{world.Customer.PublicId}}","from":"2026-04-01","to":"2026-06-30"}""");
    }

    private static DateTimeOffset At(int year, int month, int day) => new(year, month, day, 9, 0, 0, TimeSpan.Zero);

    private static async Task<CustomerPerformanceWorld> WorldAsync()
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        return world;
    }

    private static async Task<Guid> CreateAsync(CustomerPerformanceWorld world, string period)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", world.Token, new
        {
            reportId = ReportId,
            parameters = new { customerId = world.Customer.PublicId, period },
            cron = "0 9 3 * *",
            isActive = true
        });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> ScheduledExecutionAsync(Guid schedulePublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var schedule = await db.ReportSchedules.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.PublicId == schedulePublicId);
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ScheduleId == schedule.Id)
            .Select(row => row.PublicId)
            .SingleAsync();
    }
}
