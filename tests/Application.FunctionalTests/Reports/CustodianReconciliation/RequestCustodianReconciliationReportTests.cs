using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.CustodianReconciliation.CustodianReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustodianReconciliation;

/// <summary>Custodian-reconciliation-report R2–R4, R7: a request of the report by a TenantAdmin.</summary>
[Parallelizable]
public class RequestCustodianReconciliationReportTests : TestBase
{
    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    [Test]
    public async Task WithoutBearer_Is401WithoutRedirect()
    {
        var response = await RequestAsync(null, new { safekeepingAccountId = Guid.NewGuid() });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task ATenantAdmin_Queues_WithTheSnapshotOfTheAccount_OrOfTheAccountAndTheRun_AndNoAsOf()
    {
        var world = await WorldAsync();
        var account = world.Safekeeping.PublicId;
        var run = await RunAsync(world);

        var newest = await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = account });
        var named = await QueueAsync(world.TenantAdmin, new { reconciliationId = run, safekeepingAccountId = account });

        var row = await PerformanceReportHttp.ReadExecutionAsync(newest);
        (row.TriggerKind, row.Status, row.AsOf).ShouldBe(("Manual", "Queued", (DateTimeOffset?)null));
        row.Parameters.ShouldBe($$"""{"safekeepingAccountId":"{{account}}"}""");
        (await PerformanceReportHttp.ReadExecutionAsync(named)).Parameters
            .ShouldBe($$"""{"safekeepingAccountId":"{{account}}","reconciliationId":"{{run}}"}""");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued.ShouldBe([newest, named]);
    }

    [Test]
    public async Task AnAdviserACustomerAndASystemAdmin_Are403_OnARequestASchedulesAndTheExecutions()
    {
        var world = await WorldAsync();
        await RunAsync(world);
        var system = await TenantHttp.SignInSystemAdmin();
        var parameters = new { safekeepingAccountId = world.Safekeeping.PublicId };

        foreach (var token in new[] { world.Adviser, world.CustomerToken, system.AccessToken })
        {
            (await RequestAsync(token, parameters)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await ScheduleAsync(token, parameters)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await TenantHttp.Send(HttpMethod.Get, "/reports/executions?scope=Tenant", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task AReportNotGranted_Is404()
    {
        var world = await WorldAsync(granted: false);
        await RunAsync(world);

        (await RequestAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId })).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task EachBadParameter_Is400WithItsMessage()
    {
        var world = await WorldAsync();
        await RunAsync(world);
        var account = world.Safekeeping.PublicId;

        (await ErrorsAsync(world.TenantAdmin, new { })).ShouldBeError("safekeepingAccountId", "safekeepingAccountId is required.");
        (await ErrorsAsync(world.TenantAdmin, new { safekeepingAccountId = Guid.Empty }))
            .ShouldBeError("safekeepingAccountId", "safekeepingAccountId is required.");
        (await ErrorsAsync(world.TenantAdmin, new { safekeepingAccountId = "SK-1" })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(world.TenantAdmin, new { safekeepingAccountId = account, tenantId = world.Tenant.PublicId }))
            .ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(world.TenantAdmin, new { safekeepingAccountId = account, period = "LastMonth" }))
            .ShouldBeError("parameters", "parameters are not valid.");
        (await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = account, reconciliationId = Guid.Empty })).ShouldNotBe(Guid.Empty);
    }

    /// <summary>R7: a request for the newest run of an account with none is refused; a named run is not checked so.</summary>
    [Test]
    public async Task AnAccountWithNoRun_Is400WithItsMessage()
    {
        var world = await WorldAsync();

        (await ErrorsAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId }))
            .ShouldBeError("safekeepingAccountId", NoRun);
        (await RequestAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId, reconciliationId = Guid.NewGuid() }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>R4: the stored runs of an inactive account are still the record of its days.</summary>
    [Test]
    public async Task AnInactiveAccountWithARun_IsTaken()
    {
        var world = await WorldAsync();
        var run = await RunAsync(world);
        await DisableAccountAsync(world.Safekeeping.Id);

        (await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId })).ShouldNotBe(Guid.Empty);
        (await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId, reconciliationId = run }))
            .ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task ARunOfAnotherAccountOfTheTenant_Is404()
    {
        var world = await WorldAsync();
        await RunAsync(world);
        var nzd = await SafekeepingHttp.EnsureActiveAsync(world.Tenant.Id, "NZD");
        var nzdRun = await RunAsync(world, nzd.PublicId);

        (await RequestAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId, reconciliationId = nzdRun }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = nzd.PublicId, reconciliationId = nzdRun })).ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task TwoTenants_TheAccountAndTheRunOfTheOther_Are404_AndItsTenantAdminDoesNotSeeTheExecution()
    {
        var north = await WorldAsync();
        var south = await WorldAsync("South Advisory", "south-advisory");
        await RunAsync(north);
        var southRun = await RunAsync(south);

        (await RequestAsync(north.TenantAdmin, new { safekeepingAccountId = south.Safekeeping.PublicId })).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(north.TenantAdmin, new { safekeepingAccountId = north.Safekeeping.PublicId, reconciliationId = southRun }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(north.TenantAdmin, new { safekeepingAccountId = Guid.NewGuid() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var executionId = await QueueAsync(north.TenantAdmin, new { safekeepingAccountId = north.Safekeeping.PublicId });
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}", south.TenantAdmin)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}", north.TenantAdmin)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}", north.SecondTenantAdmin)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
    }
}
