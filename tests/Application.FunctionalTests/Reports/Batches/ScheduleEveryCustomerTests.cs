using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R18–R20, R22: a schedule for every Customer, created, changed, disabled and listed.</summary>
[Parallelizable]
public class ScheduleEveryCustomerTests : TestBase
{
    private const string Quarterly = "0 9 3 1,4,7,10 *";

    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    private static RecordingReportScheduler Scheduler => FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>();

    private sealed record North(int TenantId, Guid TenantPublicId, string Admin, string Adviser, Guid Customer);

    private static async Task<North> NorthAsync()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId, StatementId);
        await CustomerPerformanceDb.OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", CustomerPerformanceDb.Jun(15));
        return new North(tenant.Id, tenant.PublicId, tokens.AccessToken, (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            customer.PublicId);
    }

    private static Task<HttpResponseMessage> CreateAsync(string? token, object parameters, bool? everyCustomer = true, Guid? reportId = null) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", token,
            new { reportId = reportId ?? StatementId, everyCustomer, parameters, cron = Quarterly, isActive = true });

    private static async Task<Guid> CreatedAsync(string token, string period = "LastQuarter")
    {
        var response = await CreateAsync(token, new { period });
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    // R18: a schedule for every Customer stores { period } and its recurring job.
    [Test]
    public async Task ASchedule_ForEveryCustomer_Is201_AndListed()
    {
        var north = await NorthAsync();

        var id = await CreatedAsync(north.Admin);

        var stored = await ScheduleAsync(id);
        (stored.EveryCustomer, stored.ParametersJson, stored.Cron, stored.IsActive).ShouldBe((true, """{"period":"LastQuarter"}""", Quarterly, true));
        Scheduler.Recurring.ShouldBe([(id, Quarterly)]);
        var item = (await ListAsync(north.Admin, "?scope=Customer")).Single();
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("everyCustomer").GetBoolean().ShouldBeTrue();
        item.GetProperty("parameters").GetRawText().ShouldBe("""{"period":"LastQuarter"}""");
        item.GetProperty("reportName").GetString().ShouldBe("Customer Statement");
    }

    [Test]
    public async Task EachBadParameter_Is400AtItsField()
    {
        var north = await NorthAsync();

        async Task ShouldRefuse(object parameters, string key, string message)
        {
            var errors = await CorporateActionHttp.ErrorsAsync(await CreateAsync(north.Admin, parameters));
            errors.Keys.ShouldBe([key]);
            errors[key].ShouldBe([message]);
        }

        await ShouldRefuse(new { }, "period", "period is required.");
        await ShouldRefuse(new { customerId = north.Customer, period = "LastQuarter" }, "customerId",
            "A schedule for every customer names no customer.");
        await ShouldRefuse(new { from = "2026-10-01", to = "2026-12-31" }, "period", "A schedule of this report takes period, not from and to.");
        await ShouldRefuse(new { period = "Quarterly" }, "period", "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        await ShouldRefuse(new { period = "LastQuarter", asOf = "2026-12-31" }, "parameters", "unknown field.");
        Scheduler.Recurring.ShouldBeEmpty();
    }

    // R18: the schedule of today for one Customer is unchanged with everyCustomer omitted or false.
    [Test]
    public async Task EveryCustomerOmittedOrFalse_IsAScheduleForOneCustomer()
    {
        var north = await NorthAsync();

        foreach (var everyCustomer in new bool?[] { null, false })
        {
            var response = await CreateAsync(north.Admin, new { customerId = north.Customer, period = "LastQuarter" }, everyCustomer);
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        }

        (await ListAsync(north.Admin, "?scope=Customer")).Select(item => item.GetProperty("everyCustomer").GetBoolean()).ShouldBe([false, false]);
        var noCustomer = await CorporateActionHttp.ErrorsAsync(await CreateAsync(north.Admin, new { period = "LastQuarter" }, everyCustomer: false));
        noCustomer.Keys.ShouldBe(["customerId"]);
    }

    // R4, R18: a report with no batch side.
    [Test]
    public async Task AReportWithNoBatchSide_Is404()
    {
        var north = await NorthAsync();
        await GrantAsync(north.TenantPublicId, TransactionsId);

        (await CreateAsync(north.Admin, new { period = "LastQuarter" }, reportId: TransactionsId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // R18, R19: an Adviser may not create, change or disable a schedule for every Customer.
    [Test]
    public async Task AnAdviser_Is403_OnCreateUpdateAndDisable()
    {
        var north = await NorthAsync();
        var id = await CreatedAsync(north.Admin);
        var item = (await ListAsync(north.Admin, "?scope=Customer")).Single();

        (await CreateAsync(north.Adviser, new { period = "LastQuarter" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await UpdateAsync(north.Adviser, id, new { period = "LastMonth" }, item.GetProperty("rowVersion").GetString()!))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantHttp.Send(HttpMethod.Post, $"/reports/schedules/{id}/disable", north.Adviser)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ScheduleAsync(id)).IsActive.ShouldBeTrue();
    }

    // R20: listed for a TenantAdmin only; the filter; left off with customerId.
    [Test]
    public async Task TheList_ShowsThemToATenantAdminOnly_WithTheFilter()
    {
        var north = await NorthAsync();
        var every = await CreatedAsync(north.Admin);
        var one = await CreatedOneAsync(north.Admin, north.Customer);

        (await ListAsync(north.Admin, "?scope=Customer")).Select(Id).ShouldBe([every, one], ignoreOrder: true);
        (await ListAsync(north.Admin, "?scope=Customer&everyCustomer=true")).Select(Id).ShouldBe([every]);
        (await ListAsync(north.Admin, "?scope=Customer&everyCustomer=false")).Select(Id).ShouldBe([one]);
        (await ListAsync(north.Admin, $"?scope=Customer&customerId={north.Customer}")).Select(Id).ShouldBe([one]);
        (await ListAsync(north.Adviser, "?scope=Customer")).Select(Id).ShouldBe([one]);
        (await ListAsync(north.Adviser, "?scope=Customer&everyCustomer=true")).ShouldBeEmpty();
        var oneItem = (await ListAsync(north.Admin, "?scope=Customer&everyCustomer=false")).Single();
        oneItem.GetProperty("everyCustomer").GetBoolean().ShouldBeFalse();
        (await TenantHttp.Send(HttpMethod.Get, "/reports/schedules?everyCustomer=maybe", north.Admin)).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
    }

    // R19: a PUT changes period, cron and isActive; everyCustomer may be left out, and may not change.
    [Test]
    public async Task APut_ChangesThePeriod_AndKeepsEveryCustomer_WhichCannotChange()
    {
        var north = await NorthAsync();
        var id = await CreatedAsync(north.Admin);
        var one = await CreatedOneAsync(north.Admin, north.Customer);

        var response = await UpdateAsync(north.Admin, id, new { period = "LastMonth" }, await RowVersionAsync(north.Admin, id), cron: "0 9 3 * *");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var stored = await ScheduleAsync(id);
        (stored.EveryCustomer, stored.ParametersJson, stored.Cron).ShouldBe((true, """{"period":"LastMonth"}""", "0 9 3 * *"));

        var same = await UpdateAsync(north.Admin, id, new { period = "LastQuarter" }, await RowVersionAsync(north.Admin, id), everyCustomer: true);
        same.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var toOne = await CorporateActionHttp.ErrorsAsync(await UpdateAsync(
            north.Admin, id, new { customerId = north.Customer, period = "LastQuarter" }, await RowVersionAsync(north.Admin, id), everyCustomer: false));
        toOne["everyCustomer"].ShouldBe(["A schedule stays for one customer or for every customer."]);
        var toEvery = await CorporateActionHttp.ErrorsAsync(await UpdateAsync(
            north.Admin, one, new { period = "LastQuarter" }, await RowVersionAsync(north.Admin, one), everyCustomer: true));
        toEvery["everyCustomer"].ShouldBe(["A schedule stays for one customer or for every customer."]);

        var bad = await CorporateActionHttp.ErrorsAsync(await UpdateAsync(
            north.Admin, id, new { customerId = north.Customer, period = "LastQuarter" }, await RowVersionAsync(north.Admin, id)));
        bad.Keys.ShouldBe(["customerId"]);
    }

    [Test]
    public async Task ATenantAdmin_DisablesIt()
    {
        var north = await NorthAsync();
        var id = await CreatedAsync(north.Admin);

        (await TenantHttp.Send(HttpMethod.Post, $"/reports/schedules/{id}/disable", north.Admin)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ScheduleAsync(id)).IsActive.ShouldBeFalse();
        Scheduler.Removed.ShouldBe([id]);
    }

    // R22: revoking the grant acts on a schedule for every Customer as on any schedule of the report.
    [Test]
    public async Task RevokingTheGrant_RemovesItsRecurringJob()
    {
        var north = await NorthAsync();
        var id = await CreatedAsync(north.Admin);
        var system = await TenantHttp.SignInSystemAdmin();

        var revoke = await TenantHttp.Send(HttpMethod.Delete, $"/tenants/{north.TenantPublicId}/reports/{StatementId}", system.AccessToken);
        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent, await revoke.Content.ReadAsStringAsync());

        Scheduler.Removed.ShouldContain(id);
    }

    // R21: a run with a fixed clock makes a Scheduled batch with the days of the quarter, and its job makes the executions.
    [Test]
    public async Task ARunOnTheThird_MakesABatchOfTheQuarter_AndItsJobTheScheduledExecutions()
    {
        var w = await BatchWorld.CreateAsync();
        var scheduleId = await CreatedAsync(w.Token);
        var runAt = new DateTimeOffset(2026, 7, 3, 9, 0, 0, TimeSpan.Zero);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);

        var batchId = (await BatchesOfAsync(scheduleId)).Single();
        var batch = await ReadBatchAsync(batchId);
        (batch.TriggerKind, batch.TriggeredByUserId, batch.ParametersJson, batch.StartedAt)
            .ShouldBe(("Scheduled", (int?)null, """{"from":"2026-04-01","to":"2026-06-30"}""", (DateTimeOffset?)null));
        Scheduler.EnqueuedBatches.ShouldBe([batchId]);
        Scheduler.Enqueued.ShouldBeEmpty();

        await RunBatchAsync(batchId, runAt);

        var items = await ItemsAsync(batchId);
        items.Select(item => item.CustomerId).ShouldBe([w.Ava.PublicId, w.Ned.PublicId]);
        items.ShouldAllBe(item => item.TriggerKind == "Scheduled" && item.TriggeredByUserId == null && item.ScheduleId == batch.ScheduleId);
        items[1].Parameters.ShouldBe($$"""{"customerId":"{{w.Ned.PublicId}}","from":"2026-04-01","to":"2026-06-30"}""");
        items[1].Status.ShouldBe("Succeeded", items[1].ErrorMessage);
    }

    // R21: a run that comes before its period can be read makes a batch whose executions fail with their reason.
    [Test]
    public async Task ARunOnTheFirst_MakesABatchWhoseExecutionsFail_WithTheirReason()
    {
        var w = await BatchWorld.CreateAsync();
        var scheduleId = await CreatedAsync(w.Token);
        var runAt = new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

        await FixedClockReportJob.RunScheduledAsync(scheduleId, runAt);
        var batchId = (await BatchesOfAsync(scheduleId)).Single();
        await RunBatchAsync(batchId, runAt);

        var failed = await ReadAsync(w.Token, $"/reports/batches/{batchId}/items");
        failed.GetProperty("items").EnumerateArray()
            .Select(item => (item.GetProperty("status").GetString(), item.GetProperty("failureReason").GetString()))
            .ShouldBe([
                ("Failed", "to must be on or before 2026-06-29, the last day whose prices are final."),
                ("Failed", "to must be on or before 2026-06-29, the last day whose prices are final.")
            ]);
    }

    // R21: an inactive schedule makes no batch; a schedule for one Customer runs as before.
    [Test]
    public async Task AnInactiveSchedule_MakesNoBatch_AndAScheduleForOneCustomer_RunsAsBefore()
    {
        var w = await BatchWorld.CreateAsync();
        var every = await CreatedAsync(w.Token);
        (await TenantHttp.Send(HttpMethod.Post, $"/reports/schedules/{every}/disable", w.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var one = await CreatedOneAsync(w.Token, w.Ned.PublicId);
        var runAt = new DateTimeOffset(2026, 7, 3, 9, 0, 0, TimeSpan.Zero);

        await FixedClockReportJob.RunScheduledAsync(every, runAt);
        await FixedClockReportJob.RunScheduledAsync(one, runAt);

        (await BatchesOfAsync(every)).ShouldBeEmpty();
        (await BatchesOfAsync(one)).ShouldBeEmpty();
        Scheduler.EnqueuedBatches.ShouldBeEmpty();
        Scheduler.Enqueued.Count.ShouldBe(1);
    }

    private static async Task<List<Guid>> BatchesOfAsync(Guid scheduleId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await (
            from batch in db.ReportBatches.IgnoreQueryFilters()
            join schedule in db.ReportSchedules.IgnoreQueryFilters() on batch.ScheduleId equals schedule.Id
            where schedule.PublicId == scheduleId
            select batch.PublicId).ToListAsync();
    }

    private static Guid Id(JsonElement item) => item.GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedOneAsync(string token, Guid customerId)
    {
        var response = await CreateAsync(token, new { customerId, period = "LastQuarter" }, everyCustomer: null);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<List<JsonElement>> ListAsync(string token, string query)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, $"/reports/schedules{query}", token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static async Task<string> RowVersionAsync(string token, Guid id) =>
        (await ListAsync(token, "?scope=Customer")).Single(item => Id(item) == id).GetProperty("rowVersion").GetString()!;

    private static Task<HttpResponseMessage> UpdateAsync(
        string token, Guid id, object parameters, string rowVersion, string cron = Quarterly, bool? everyCustomer = null) =>
        TenantHttp.Send(HttpMethod.Put, $"/reports/schedules/{id}", token,
            new { reportId = StatementId, parameters, cron, isActive = true, rowVersion, everyCustomer });

    private static async Task<ReportSchedule> ScheduleAsync(Guid id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ReportSchedules.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == id);
    }
}
