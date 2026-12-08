using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerTransactions;

/// <summary>Report-schedule-period R2, R5, R17–R20, R23: a run of a Customer Transactions schedule with a schedule
/// period stores the two dates of its run day on the execution, with a fixed clock.</summary>
[Parallelizable]
public class RunScheduledCustomerTransactionsPeriodTests : TestBase
{
    private static readonly Guid CustomerTransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    [SetUp]
    public void ClearScheduler()
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();
    }

    [Test]
    public async Task EachRun_StoresTheDatesOfItsRunDay_AndNoPeriod()
    {
        var firm = await FirmAsync();
        var scheduleId = await CreateAsync(firm.Admin, new { customerId = firm.Customer, period = "LastMonth", includeClosedAccounts = true });

        await FixedClockReportJob.RunScheduledAsync(scheduleId, At(2027, 1, 3, 9));
        await FixedClockReportJob.RunScheduledAsync(scheduleId, At(2027, 2, 3, 9));

        var executions = await ReadExecutionsAsync(scheduleId);
        executions.Count.ShouldBe(2);
        executions.ShouldAllBe(row => row.TriggerKind == "Scheduled" && row.Status == "Queued"
                                      && row.AsOf == null && row.TriggeredByUserId == null);
        executions[0].Parameters.ShouldBe(
            $$"""{"customerId":"{{firm.Customer}}","from":"2026-12-01","to":"2026-12-31","includeClosedAccounts":true}""");
        executions[1].Parameters.ShouldBe(
            $$"""{"customerId":"{{firm.Customer}}","from":"2027-01-01","to":"2027-01-31","includeClosedAccounts":true}""");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued
            .ShouldBe(executions.Select(row => row.PublicId).ToList());
    }

    [TestCase("LastQuarter", "2026-10-01", "2026-12-31")]
    [TestCase("LastHalfYear", "2026-07-01", "2026-12-31")]
    [TestCase("LastYear", "2026-01-01", "2026-12-31")]
    public async Task ARunOfEachPeriod_StoresItsDays(string period, string from, string to)
    {
        var firm = await FirmAsync();
        var scheduleId = await CreateAsync(firm.Admin, new { customerId = firm.Customer, period });

        await FixedClockReportJob.RunScheduledAsync(scheduleId, At(2027, 1, 3, 9));

        (await ReadExecutionsAsync(scheduleId)).Single().Parameters.ShouldBe(
            $$"""{"customerId":"{{firm.Customer}}","from":"{{from}}","to":"{{to}}","includeClosedAccounts":false}""");
    }

    [Test]
    public async Task AScheduleWithTwoDates_StoresItsParametersAsTheyAre()
    {
        var firm = await FirmAsync();
        var scheduleId = await CreateAsync(firm.Admin, new { customerId = firm.Customer, from = "2026-01-01", to = "2026-03-31" });

        await FixedClockReportJob.RunScheduledAsync(scheduleId, At(2027, 1, 3, 9));

        (await ReadExecutionsAsync(scheduleId)).Single().Parameters.ShouldBe(
            $$"""{"customerId":"{{firm.Customer}}","from":"2026-01-01","to":"2026-03-31","includeClosedAccounts":false}""");
    }

    [Test]
    public async Task ARunOnTheFirst_ReadsTheLedger_AndSucceeds_WithTheSameSnapshotAsARequestByHand()
    {
        var firm = await FirmAsync();
        var account = await AccountHttp.OpenAccountAsync(firm.Admin, firm.Customer, "Everyday", "Bank");
        var lastNight = HandEntryHttp.Cash(account, "TransferIn", 9.00m, "2026-11-30T23:00:00Z");
        lastNight["memo"] = "last-night-of-november";
        (await HandEntryHttp.PostAsync(firm.Admin, lastNight)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var december = HandEntryHttp.Cash(account, "TransferIn", 5.00m, "2026-12-01T00:00:00Z");
        december["memo"] = "first-of-december";
        (await HandEntryHttp.PostAsync(firm.Admin, december)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var scheduleId = await CreateAsync(firm.Admin, new { customerId = firm.Customer, period = "LastMonth" });
        var runAt = At(2026, 12, 1, 9);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var scheduled = (await ReadExecutionsAsync(scheduleId)).Single();
        await FixedClockReportJob.ExecuteAsync(scheduled.PublicId, runAt);

        var (status, error, key) = await ReadResultAsync(scheduled.PublicId);
        status.ShouldBe("Succeeded", error);
        var text = ReadPdf(await File.ReadAllBytesAsync(Path.Combine(ReportStoragePaths.Root, key!)));
        text.ShouldContain("From: 2026-11-01");
        text.ShouldContain("To: 2026-11-30");
        text.ShouldContain("last-night-of-november");
        text.ShouldNotContain("first-of-december");

        var request = await TenantHttp.Send(HttpMethod.Post, "/reports/request", firm.Admin, new
        {
            reportId = CustomerTransactionsId,
            parameters = new { customerId = firm.Customer, from = "2026-11-01", to = "2026-11-30" }
        });
        request.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var json = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
        (await ReadParametersAsync(json.RootElement.GetProperty("id").GetGuid())).ShouldBe(scheduled.Parameters);
    }

    [Test]
    public async Task TheExecutionItem_HasTheDates()
    {
        var firm = await FirmAsync();
        var scheduleId = await CreateAsync(firm.Admin, new { customerId = firm.Customer, period = "LastQuarter" });

        await FixedClockReportJob.RunScheduledAsync(scheduleId, At(2027, 1, 3, 9));

        var list = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions?scope=Customer&customerId={firm.Customer}", firm.Admin);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var item = json.RootElement.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("triggerKind").GetString().ShouldBe("Scheduled");
        var parameters = item.GetProperty("parameters");
        parameters.GetProperty("from").GetString().ShouldBe("2026-10-01");
        parameters.GetProperty("to").GetString().ShouldBe("2026-12-31");
        parameters.TryGetProperty("period", out _).ShouldBeFalse(parameters.GetRawText());
    }

    private static DateTimeOffset At(int year, int month, int day, int hour) =>
        new(year, month, day, hour, 0, 0, TimeSpan.Zero);

    private static async Task<Guid> CreateAsync(string accessToken, object parameters)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, new
        {
            reportId = CustomerTransactionsId,
            parameters,
            cron = "0 9 3 * *",
            isActive = true
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await CustodialHttp.ReadIdAsync(response);
    }

    private static async Task<List<ExecutionRow>> ReadExecutionsAsync(Guid schedulePublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var schedule = await db.ReportSchedules.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.PublicId == schedulePublicId);
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ScheduleId == schedule.Id)
            .OrderBy(row => row.Id)
            .Select(row => new ExecutionRow(
                row.PublicId, row.TriggerKind, row.Status, row.AsOf, row.TriggeredByUserId, row.ParametersJson))
            .ToListAsync();
    }

    private static async Task<string> ReadParametersAsync(Guid executionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.PublicId == executionId)
            .Select(row => row.ParametersJson)
            .SingleAsync();
    }

    private static async Task<(string Status, string? ErrorMessage, string? Key)> ReadResultAsync(Guid executionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(execution => execution.PublicId == executionId);
        return (row.Status, row.ErrorMessage, row.ResultStorageKey);
    }

    private static string ReadPdf(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join('\n', document.GetPages().Select(page => page.Text));
    }

    /// <summary>A firm with the report granted, its TenantAdmin's token and a Customer.</summary>
    private static async Task<(string Admin, Guid Customer)> FirmAsync()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Run Period", "firm-run-period");
        await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess", "tess@firm-run-period", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@firm-run-period", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee", "cee@firm-run-period", "Password1!", tenant.Id, adviser.Id);
        var system = await TenantHttp.SignInSystemAdmin();
        (await TenantHttp.Send(HttpMethod.Post, $"/tenants/{tenant.PublicId}/reports", system.AccessToken, new { reportId = CustomerTransactionsId }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var admin = await FunctionalTestSetup.Oidc.SignInAsync("tess@firm-run-period", "Password1!", "firm-run-period");
        return (admin.AccessToken, customer.PublicId);
    }

    private sealed record ExecutionRow(
        Guid PublicId,
        string TriggerKind,
        string Status,
        DateTimeOffset? AsOf,
        int? TriggeredByUserId,
        string Parameters);
}
