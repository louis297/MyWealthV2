using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>
/// Trade-confirmation R2, R27: <c>POST /reports/executions/{id}/retry</c>. A TenantAdmin has a failed document made again;
/// the failed execution is not changed. Cross-tenant: another Tenant's execution is 404.
/// </summary>
[Parallelizable]
public class RetryReportExecutionTests : TestBase
{
    private static RecordingReportScheduler Scheduler =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>();

    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    private static Task<HttpResponseMessage> RetryAsync(string? token, Guid executionId) =>
        TenantHttp.Send(HttpMethod.Post, $"/reports/executions/{executionId}/retry", token);

    /// <summary>North with the report on for Ned, a fill of 4 ACME posted and its confirmation Failed.</summary>
    private static async Task<(OrderWorld World, Guid OrderId, string FillReport, Guid Failed)> FailedAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var world = await OrderWorld.CreateAsync(name, code);
        await GrantAsync(world.Tenant.PublicId);
        await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: true);
        var (orderId, fillReport) = await BrokenTradeTests.FilledAsync(world, 4m);
        await DeliverEventsAsync();
        var failed = (await ExecutionsAsync(world.Tenant.Id)).Single().PublicId;
        await BatchHttp.SetExecutionStatusAsync(failed, "Failed");
        Scheduler.Clear();
        return (world, orderId, fillReport, failed);
    }

    [Test]
    public async Task ATenantAdmin_HasAFailedConfirmationMadeAgain_AndTheFailedOneIsNotChanged()
    {
        var (world, _, _, failed) = await FailedAsync();
        var before = (await ExecutionsAsync(world.Tenant.Id)).Single();

        var response = await RetryAsync(world.TenantAdmin, failed);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("id").GetGuid();
        var executions = await ExecutionsAsync(world.Tenant.Id);
        executions.Count.ShouldBe(2);
        var old = executions.Single(row => row.PublicId == failed);
        (old.Status, old.ParametersJson, old.EventKey, old.LastModified).ShouldBe(("Failed", before.ParametersJson, before.EventKey, before.LastModified));
        var retry = executions.Single(row => row.PublicId == id);
        (retry.Status, retry.TriggerKind, retry.ParametersJson, retry.EventKey, retry.TriggeredByUserId)
            .ShouldBe(("Queued", "Event", before.ParametersJson, before.EventKey, (int?)await BatchHttp.PersonIdAsync("tess@north-advisory.example")));
        Scheduler.Enqueued.ShouldBe([id]);
    }

    // R27: a notice is made again like a confirmation.
    [Test]
    public async Task AFailedNotice_IsMadeAgain()
    {
        var (world, orderId, fillReport, confirmation) = await FailedAsync();
        await BatchHttp.SetExecutionStatusAsync(confirmation, "Succeeded");
        BrokerHttp.Feed.AddBroken(orderId, fillReport);
        await BrokerHttp.RunReportsAsync();
        await DeliverEventsAsync();
        var notice = (await ExecutionsAsync(world.Tenant.Id)).Last().PublicId;
        await BatchHttp.SetExecutionStatusAsync(notice, "Failed");

        (await RetryAsync(world.TenantAdmin, notice)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Test]
    public async Task AnExecutionWithNoEventKey_Is400()
    {
        var (world, _, _, _) = await FailedAsync();
        var manual = await StoreAsync(world.Tenant.Id, world.Customer.PublicId, "Manual");
        await BatchHttp.SetExecutionStatusAsync(manual, "Failed");

        await ShouldBeRefusedAsync(world.TenantAdmin, manual, "Only a report made by an event is made again here.");
    }

    [TestCase("Queued")]
    [TestCase("Running")]
    [TestCase("Succeeded")]
    public async Task AnExecutionThatDidNotFail_Is400(string status)
    {
        var (world, _, _, failed) = await FailedAsync();
        await BatchHttp.SetExecutionStatusAsync(failed, status);

        await ShouldBeRefusedAsync(world.TenantAdmin, failed, "This report did not fail.");
    }

    [Test]
    public async Task AnExecutionMadeAgainAlready_Is400()
    {
        var (world, _, _, failed) = await FailedAsync();
        (await RetryAsync(world.TenantAdmin, failed)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        await ShouldBeRefusedAsync(world.TenantAdmin, failed, "This report was made again already.");
    }

    [Test]
    public async Task AReportNoLongerActiveOrGranted_Is400()
    {
        var (world, _, _, failed) = await FailedAsync();

        await BatchHttp.SetCatalogAsync(ReportId, active: false, triggers: """["event"]""");
        await ShouldBeRefusedAsync(world.TenantAdmin, failed, "The report is no longer available.");

        await BatchHttp.SetCatalogAsync(ReportId, active: true, triggers: """["event"]""");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.TenantReports.IgnoreQueryFilters().Where(row => row.TenantId == world.Tenant.Id).ExecuteDeleteAsync();
        }

        await ShouldBeRefusedAsync(world.TenantAdmin, failed, "The report is no longer available.");
    }

    [Test]
    public async Task AConfirmationWhoseTradeWasCancelled_Is400()
    {
        var (world, orderId, fillReport, failed) = await FailedAsync();
        BrokerHttp.Feed.AddBroken(orderId, fillReport);
        await BrokerHttp.RunReportsAsync();

        await ShouldBeRefusedAsync(world.TenantAdmin, failed, "This trade was cancelled by the broker.");
    }

    [Test]
    public async Task WithoutBearer_Is401WithoutRedirect()
    {
        var response = await RetryAsync(null, Guid.NewGuid());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task AnAdviserACustomerAndASystemAdmin_Are403()
    {
        var (world, _, _, failed) = await FailedAsync();
        var system = await TenantHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.Adviser, world.CustomerToken, system.AccessToken })
        {
            (await RetryAsync(token, failed)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
    }

    // Two tenants: another Tenant's execution, and an id that is no execution, are 404, not 403.
    [Test]
    public async Task AnotherTenantsExecution_AndAnUnknownId_Are404()
    {
        var north = await FailedAsync();
        var south = await FailedAsync("South Advisory", "south-advisory");

        (await RetryAsync(north.World.TenantAdmin, south.Failed)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RetryAsync(north.World.TenantAdmin, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ExecutionsAsync(south.World.Tenant.Id)).ShouldHaveSingleItem();
    }

    private static async Task ShouldBeRefusedAsync(string token, Guid executionId, string message)
    {
        var response = await RetryAsync(token, executionId);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await CorporateActionHttp.ErrorsAsync(response))["Status"].ShouldBe([message]);
    }
}
