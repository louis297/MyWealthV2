using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement.StatementHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;

/// <summary>Customer-statement R4–R6, §8.2: <c>POST /reports/request</c> for the report <c>customer-statement</c>, its
/// parameters and the checks against the Customer, with the world of customer-performance §1.1.</summary>
[Parallelizable]
public class RequestCustomerStatementTests : TestBase
{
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
            await StatementHttp.GrantAsync(world.Tenant.PublicId);
        }

        return world;
    }

    [Test]
    public async Task TwoDates_QueueAnExecution_WithASnapshotOfWhatWasSent()
    {
        var world = await WorldAsync();
        var customerId = world.Customer.PublicId;

        var executionId = await QueueAsync(world.Token, new { customerId, from = "2026-06-15", to = "2026-07-05" });

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.TriggerKind, row.Status, row.AsOf, row.Parameters)
            .ShouldBe(("Manual", "Queued", null, $$"""{"customerId":"{{customerId}}","from":"2026-06-15","to":"2026-07-05"}"""));
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued.ShouldContain(executionId);
    }

    [Test]
    public async Task AFromBeforeTheFirstDay_IsAccepted()
    {
        var world = await WorldAsync();

        var executionId = await QueueAsync(world.Token, new { customerId = world.Customer.PublicId, from = "2026-04-01", to = "2026-06-30" });

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Parameters
            .ShouldBe($$"""{"customerId":"{{world.Customer.PublicId}}","from":"2026-04-01","to":"2026-06-30"}""");
    }

    [Test]
    public async Task EachBadParameter_Is400AtItsField()
    {
        var world = await WorldAsync();
        var (token, customerId) = (world.Token, world.Customer.PublicId);
        var lastFinal = PerformanceReportHttp.LastFinalDay;

        (await ErrorsAsync(token, new { from = "2026-06-15", to = "2026-07-05" })).ShouldBeError("customerId", "customerId is required.");
        (await ErrorsAsync(token, new { customerId, to = "2026-07-05" })).ShouldBeError("from", "from is required.");
        (await ErrorsAsync(token, new { customerId, from = "2026-06-15" })).ShouldBeError("to", "to is required.");
        (await ErrorsAsync(token, new { customerId, from = "2026-02-30", to = "2026-07-05" })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(token, new { customerId, from = "2026-06-15", to = "2026-07-05", asOf = "2026-07-05" }))
            .ShouldBeError("parameters", "unknown field.");
        (await ErrorsAsync(token, new { customerId, period = "LastQuarter" })).ShouldBeError("period", "period is for a schedule.");
        (await ErrorsAsync(token, new { customerId, from = "2026-06-15", to = Day(lastFinal.AddDays(1)) }))
            .ShouldBeError("to", $"to must be on or before {Day(lastFinal)}, the last day whose prices are final.");
        (await ErrorsAsync(token, new { customerId, from = "2026-07-03", to = "2026-07-02" }))
            .ShouldBeError("from", "from must be on or before to.");
        (await ErrorsAsync(token, new { customerId, from = "2016-06-03", to = "2026-06-11" }))
            .ShouldBeError("from", "A period covers at most 3,660 days.");
    }

    [Test]
    public async Task APeriodTheCustomerRefuses_Is400_WithTheMessageOfTheRead()
    {
        // Valued through 5 July 2026; the first day is 15 June.
        var world = await WorldAsync();
        var (token, customerId) = (world.Token, world.Customer.PublicId);

        (await ErrorsAsync(token, new { customerId, from = "2026-06-15", to = "2026-07-06" }))
            .ShouldBeError("to", "A return can be read only up to the last day the Customer is valued for.");
        (await ErrorsAsync(token, new { customerId, from = "2026-06-01", to = "2026-06-14" }))
            .ShouldBeError("to", "A return can be read only from the first day the Customer is valued for.");
    }

    [Test]
    public async Task ACustomerWithNoAccountHeldOnThePlatform_Is400AtCustomerId()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await StatementHttp.GrantAsync(tenant.PublicId);
        var token = tokens.AccessToken;
        var parameters = new { customerId = customer.PublicId, from = "2026-04-01", to = "2026-06-30" };

        (await ErrorsAsync(token, parameters))
            .ShouldBeError("customerId", "A statement is made for a customer with an account held on the platform.");

        await CustomerPerformanceDb.OpenAsync(token, customer.PublicId, "NZD", "Old broker");
        (await ErrorsAsync(token, parameters))
            .ShouldBeError("customerId", "A statement is made for a customer with an account held on the platform.");
    }

    [Test]
    public async Task ACustomerNotValuedYet_Is400AtCustomerId()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await StatementHttp.GrantAsync(tenant.PublicId);
        await CustomerPerformanceDb.OpenCustodialAsync(tokens.AccessToken, customer.PublicId, "NZD", new DateOnly(2026, 6, 15));

        (await ErrorsAsync(tokens.AccessToken, new { customerId = customer.PublicId, from = "2026-06-15", to = "2026-06-30" }))
            .ShouldBeError("customerId", "The accounts of this customer have not been valued yet.");
    }

    [Test]
    public async Task TheReportNotGranted_Is404()
    {
        var world = await WorldAsync(grant: false);

        (await RequestAsync(world.Token, new { customerId = world.Customer.PublicId, from = "2026-06-15", to = "2026-07-05" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
