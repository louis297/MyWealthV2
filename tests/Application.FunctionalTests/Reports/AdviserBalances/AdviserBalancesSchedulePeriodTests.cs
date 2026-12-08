using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports.AdviserBalances;

/// <summary>Report-schedule-period R8, R15, R17, R22, R24: a schedule of the Adviser Balances Report for the end of a
/// schedule period, its refusals, and its runs with a fixed clock.</summary>
[Parallelizable]
public class AdviserBalancesSchedulePeriodTests : TestBase
{
    private static readonly Guid AdviserBalancesId = Guid.Parse("5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22");

    [SetUp]
    public void ClearScheduler()
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();
    }

    [Test]
    public async Task AScheduleWithAPeriod_Is201_AndTheListKeepsThePeriod()
    {
        var (admin, adviser) = await FirmAsync();

        var created = await CreateAsync(admin, new { adviserId = adviser, includeClosedAccounts = false, period = "LastQuarter" });

        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var scheduleId = await CustodialHttp.ReadIdAsync(created);
        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules", admin);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        json.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == scheduleId)
            .GetProperty("parameters").GetRawText()
            .ShouldBe($$"""{"adviserId":"{{adviser}}","includeClosedAccounts":false,"period":"LastQuarter"}""");
    }

    [Test]
    public async Task EachBadPeriod_Is400AtItsField()
    {
        var (admin, adviser) = await FirmAsync();

        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { adviserId = adviser, includeClosedAccounts = true, period = "LastMonth" })))
            .ShouldBeError("includeClosedAccounts", "A report for a past date includes every account that held cash or holdings on that day.");
        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { adviserId = adviser, period = "MonthEnd" })))
            .ShouldBeError("period", "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        (await CustodialHttp.ErrorsAsync(await CreateAsync(admin, new { adviserId = adviser, period = "LastMonth", date = "2026-03-31" })))
            .ShouldBeError("date", "A schedule names no date. Send period for the balances at the end of a period.");
        (await CustodialHttp.ErrorsAsync(await TenantHttp.Send(HttpMethod.Post, "/reports/request", admin, new
            {
                reportId = AdviserBalancesId,
                parameters = new { adviserId = adviser, period = "LastMonth" }
            })))
            .ShouldBeError("period", "period is for a schedule.");
        var scheduler = FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>();
        scheduler.Recurring.ShouldBeEmpty();
        scheduler.Enqueued.ShouldBeEmpty();
    }

    [Test]
    public async Task ARunOnTheThird_IsTheReportOfTheEndOfThePeriod_AndSucceeds()
    {
        var (admin, adviser) = await FirmAsync();
        var scheduleId = await CustodialHttp.ReadIdAsync(
            await CreateAsync(admin, new { adviserId = adviser, period = "LastMonth" }));
        var runAt = new DateTimeOffset(2026, 4, 3, 9, 0, 0, TimeSpan.Zero);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var execution = await ReadExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(execution.PublicId, runAt);

        execution.TriggerKind.ShouldBe("Scheduled");
        execution.AsOf.ShouldBe(runAt);
        execution.Parameters.ShouldBe($$"""{"adviserId":"{{adviser}}","includeClosedAccounts":false,"date":"2026-03-31"}""");
        var done = await ReadExecutionAsync(scheduleId);
        done.Status.ShouldBe("Succeeded", done.ErrorMessage);
    }

    [Test]
    public async Task ARunOnTheFirst_IsFailed_WithTheMessageOfAPastDate()
    {
        var (admin, adviser) = await FirmAsync();
        var scheduleId = await CustodialHttp.ReadIdAsync(
            await CreateAsync(admin, new { adviserId = adviser, period = "LastMonth" }));
        var runAt = new DateTimeOffset(2026, 4, 1, 9, 0, 0, TimeSpan.Zero);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var execution = await ReadExecutionAsync(scheduleId);
        await FixedClockReportJob.ExecuteAsync(execution.PublicId, runAt);

        var done = await ReadExecutionAsync(scheduleId);
        done.Parameters.ShouldBe($$"""{"adviserId":"{{adviser}}","includeClosedAccounts":false,"date":"2026-03-31"}""");
        (done.Status, done.ResultKey).ShouldBe(("Failed", null));
        done.ErrorMessage.ShouldBe("A report for a past date can be made up to the day before yesterday (UTC).");
    }

    [Test]
    public async Task AScheduleWithoutAPeriod_RunsAsTheReportOfNow()
    {
        var (admin, adviser) = await FirmAsync();
        var scheduleId = await CustodialHttp.ReadIdAsync(await CreateAsync(admin, new { adviserId = adviser }));
        var runAt = new DateTimeOffset(2026, 4, 1, 9, 0, 0, TimeSpan.Zero);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);

        var execution = await ReadExecutionAsync(scheduleId);
        execution.AsOf.ShouldBe(runAt);
        execution.Parameters.ShouldBe($$"""{"adviserId":"{{adviser}}","includeClosedAccounts":false}""");
    }

    private static Task<HttpResponseMessage> CreateAsync(string accessToken, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new
        {
            reportId = AdviserBalancesId,
            parameters,
            cron = "0 9 3 * *",
            isActive = true
        });

    private static async Task<ExecutionRow> ReadExecutionAsync(Guid schedulePublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var schedule = await db.ReportSchedules.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.PublicId == schedulePublicId);
        var row = await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(execution => execution.ScheduleId == schedule.Id);
        return new ExecutionRow(
            row.PublicId, row.TriggerKind, row.Status, row.AsOf, row.ParametersJson, row.ResultStorageKey, row.ErrorMessage);
    }

    /// <summary>A firm with the report granted, its TenantAdmin's token and an Adviser.</summary>
    private static async Task<(string Admin, Guid Adviser)> FirmAsync()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Quarter End", "firm-quarter-end");
        await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess", "tess@firm-quarter-end", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@firm-quarter-end", "Password1!", tenant.Id);
        var system = await TenantHttp.SignInSystemAdmin();
        (await TenantHttp.Send(HttpMethod.Post, $"/tenants/{tenant.PublicId}/reports", system.AccessToken, new { reportId = AdviserBalancesId }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-quarter-end", "Password1!", "firm-quarter-end");
        return (admin.AccessToken, adviser.PublicId);
    }

    private sealed record ExecutionRow(
        Guid PublicId,
        string TriggerKind,
        string Status,
        DateTimeOffset? AsOf,
        string Parameters,
        string? ResultKey,
        string? ErrorMessage);
}
