using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance.PerformanceReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;

/// <summary>Performance-report R7–R11, §8: <c>POST /reports/request</c> for the report <c>customer-performance</c>, its
/// parameters and the checks against the Customer, with the world of customer-performance §1.1.</summary>
[Parallelizable]
public class RequestCustomerPerformanceTests : TestBase
{
    private static readonly Guid CustomerTransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [SetUp]
    public void ClearScheduler()
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();
    }

    private static async Task<CustomerPerformanceWorld> WorldAsync(bool grant = true)
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        if (grant)
        {
            await GrantAsync(world.Tenant.PublicId);
        }

        return world;
    }

    [Test]
    public async Task NoDateOneDateAndTwo_QueueAnExecution_WithASnapshotOfWhatWasSent()
    {
        var world = await WorldAsync();
        var customerId = world.Customer.PublicId;

        var cases = new (object Parameters, string Snapshot)[]
        {
            (new { customerId }, $$"""{"customerId":"{{customerId}}"}"""),
            (new { customerId, from = "2026-06-22" }, $$"""{"customerId":"{{customerId}}","from":"2026-06-22"}"""),
            (new { customerId, to = "2026-06-28" }, $$"""{"customerId":"{{customerId}}","to":"2026-06-28"}"""),
            (new { customerId, from = "2026-06-22", to = "2026-07-05" }, $$"""{"customerId":"{{customerId}}","from":"2026-06-22","to":"2026-07-05"}""")
        };
        foreach (var (parameters, snapshot) in cases)
        {
            var executionId = await QueueAsync(world.Token, parameters);

            var row = await ReadExecutionAsync(executionId);
            (row.TriggerKind, row.Status, row.AsOf, row.Parameters).ShouldBe(("Manual", "Queued", null, snapshot));
            FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued.ShouldContain(executionId);
        }
    }

    [Test]
    public async Task AFromBeforeTheFirstDay_IsAccepted()
    {
        var world = await WorldAsync();

        var executionId = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId, from = "2026-01-01" });

        (await ReadExecutionAsync(executionId)).Parameters.ShouldBe($$"""{"customerId":"{{world.Customer.PublicId}}","from":"2026-01-01"}""");
    }

    [Test]
    public async Task EachBadParameter_Is400AtItsField()
    {
        var world = await WorldAsync();
        var (token, customerId) = (world.Token, world.Customer.PublicId);
        var lastFinal = LastFinalDay;

        (await ErrorsAsync(token, new { from = "2026-06-22" })).ShouldBeError("customerId", "customerId is required.");
        (await ErrorsAsync(token, new { customerId, from = "2026-02-30" })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(token, new { customerId, to = 20260705 })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(token, new { customerId, period = "last-month" })).ShouldBeError("parameters", "unknown field.");
        (await ErrorsAsync(token, new { customerId, to = Day(lastFinal.AddDays(1)) }))
            .ShouldBeError("to", $"to must be on or before {Day(lastFinal)}, the last day whose prices are final.");
        (await ErrorsAsync(token, new { customerId, from = Day(lastFinal.AddDays(1)) }))
            .ShouldBeError("from", $"from must be on or before {Day(lastFinal)}, the last day whose prices are final.");
        (await ErrorsAsync(token, new { customerId, from = "2026-07-03", to = "2026-07-02" }))
            .ShouldBeError("from", "from must be on or before to.");
        (await ErrorsAsync(token, new { customerId, from = "2016-06-03", to = "2026-06-11" }))
            .ShouldBeError("from", "A period covers at most 3,660 days.");
    }

    [Test]
    public async Task APeriodTheCustomerRefuses_Is400_WithTheMessageOfTheRead()
    {
        // Valued through 5 July 2026, a run that is far behind the clock; the first day is 15 June.
        var world = await WorldAsync();
        var (token, customerId) = (world.Token, world.Customer.PublicId);

        (await ErrorsAsync(token, new { customerId, to = "2026-07-06" }))
            .ShouldBeError("to", "A return can be read only up to the last day the Customer is valued for.");
        (await ErrorsAsync(token, new { customerId, to = "2026-06-14" }))
            .ShouldBeError("to", "A return can be read only from the first day the Customer is valued for.");
        (await ErrorsAsync(token, new { customerId, from = "2026-07-06" }))
            .ShouldBeError("from", "From must not be after To.");
    }

    [Test]
    public async Task ACustomerWithNoAccountHeldOnThePlatform_Is400AtCustomerId()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId);
        var token = tokens.AccessToken;

        (await ErrorsAsync(token, new { customerId = customer.PublicId }))
            .ShouldBeError("customerId", "A performance report is made for a customer with an account held on the platform.");

        await CustomerPerformanceDb.OpenAsync(token, customer.PublicId, "NZD", "Old broker");
        (await ErrorsAsync(token, new { customerId = customer.PublicId }))
            .ShouldBeError("customerId", "A performance report is made for a customer with an account held on the platform.");
    }

    [Test]
    public async Task ACustomerNotValuedYet_Is400AtCustomerId()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId);
        await CustomerPerformanceDb.OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", new DateOnly(2026, 6, 15));

        (await ErrorsAsync(tokens.AccessToken, new { customerId = customer.PublicId }))
            .ShouldBeError("customerId", "The accounts of this customer have not been valued yet.");
    }

    [Test]
    public async Task TheReportNotGranted_Is404()
    {
        var world = await WorldAsync(grant: false);

        (await RequestAsync(world.Token, new { customerId = world.Customer.PublicId })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AScheduleThatNamesTheReport_Is404_AlsoAfterScheduledWasAddedToTheCatalogRow()
    {
        var world = await WorldAsync();
        await GrantAsync(world.Tenant.PublicId, CustomerTransactionsId);
        var created = await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", world.Token, new
        {
            reportId = CustomerTransactionsId,
            parameters = new { customerId = world.Customer.PublicId, from = "2026-01-01", to = "2026-03-31" },
            cron = "0 9 1 * *",
            isActive = true
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var scheduleId = createdJson.RootElement.GetProperty("id").GetGuid();

        await AssertSchedulesRefusedAsync(world.Token, world.Customer.PublicId, scheduleId);

        var system = await TenantHttp.SignInSystemAdmin();
        (await TenantHttp.Send(HttpMethod.Put, $"/reports/{ReportId}", system.AccessToken,
            new { allowedTriggers = new[] { "manual", "scheduled" } })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await AssertSchedulesRefusedAsync(world.Token, world.Customer.PublicId, scheduleId);
    }

    private static async Task AssertSchedulesRefusedAsync(string token, Guid customerId, Guid scheduleId)
    {
        var parameters = new { customerId };
        (await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", token, new
        {
            reportId = ReportId,
            parameters,
            cron = "0 9 1 * *",
            isActive = true
        })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules?scope=Customer", token);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var schedule = json.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == scheduleId);
        (await TenantHttp.Send(HttpMethod.Put, $"/reports/schedules/{scheduleId}", token, new
        {
            reportId = ReportId,
            parameters,
            cron = "0 9 1 * *",
            isActive = true,
            rowVersion = schedule.GetProperty("rowVersion").GetString()
        })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
