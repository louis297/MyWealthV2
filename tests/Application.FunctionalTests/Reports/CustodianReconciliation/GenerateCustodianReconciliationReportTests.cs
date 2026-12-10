using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using static MyWealthV2.Application.FunctionalTests.Reports.CustodianReconciliation.CustodianReportHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement.GenerateFundsUnderManagementReportTests;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustodianReconciliation;

/// <summary>Custodian-reconciliation-report R6, R8, R9, R11, R12: the generation of the report from a stored run.</summary>
[Parallelizable]
public class GenerateCustodianReconciliationReportTests : TestBase
{
    /// <summary>
    /// The world of in-kind transfers with three lines of one run: ACME a timing difference (100 delivered, a buy fill of
    /// 10 not delivered), BETA a break (40 held, none at the custodian) and GAMMA agreed (5 held, 5 delivered).
    /// </summary>
    private static async Task<TransferWorld> ThreeLinesAsync()
    {
        var world = await WorldAsync();
        var beta = await OrderHttp.CreateInstrumentAsync(world.TenantAdmin, "BETA", "USD");
        await OrderHttp.InsertHoldingAsync(world.AccountId, beta, 40m);
        var gamma = await OrderHttp.CreateInstrumentAsync(world.TenantAdmin, "GAMMA", "USD");
        await OrderHttp.InsertHoldingAsync(world.AccountId, gamma, 5m);
        Deliver(world, 100m);
        Deliver(world, 5m, "GAMMA");
        var order = await world.Orders.PlaceAsync("Buy", 10m);
        await BrokerHttp.SendAsync();
        BrokerHttp.Feed.AddFill(order, 10m, 100m);
        await BrokerHttp.RunReportsAsync();
        await TransferHttp.PullAndProcessAsync();
        return world;
    }

    private static async Task<string> GenerateAsync(Guid tenantId, Guid executionId, DateTimeOffset? at = null)
    {
        await FixedClockReportJob.ExecuteAsync(executionId, at ?? DateTimeOffset.UtcNow);
        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        row.Status.ShouldBe("Succeeded", row.ErrorMessage);
        return Text(await ReadFileAsync(tenantId, executionId));
    }

    private static string Instant(DateTimeOffset at) =>
        at.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";

    [Test]
    public async Task TheExecutionSucceeds_AndThePdfHoldsTheLinesOfTheRunItem()
    {
        var world = await ThreeLinesAsync();
        var runId = await RunAsync(world);
        var run = await ReadRunAsync(world.TenantAdmin, runId);
        run.GetProperty("lines").EnumerateArray().Select(line => (line.GetProperty("symbol").GetString(), line.GetProperty("class").GetString()))
            .ShouldBe([("ACME", "Timing"), ("BETA", "Break"), ("GAMMA", "Agreed")], ignoreOrder: true);

        var executionId = await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId });
        var text = await GenerateAsync(world.Tenant.PublicId, executionId);

        text.ShouldContain("Custodian Reconciliation Report");
        text.ShouldContain("Tenant: North Advisory");
        text.ShouldContain($"Safekeeping account: Simulator Custody, Nominees, {world.Safekeeping.AccountNumber}, USD");
        text.ShouldContain($"Run id: {runId}");
        text.ShouldContain("Status: 1 break");
        text.ShouldContain($"Run: {Instant(run.GetProperty("ranAt").GetDateTimeOffset())}, by {run.GetProperty("ranBy").GetProperty("name").GetString()}");
        text.ShouldContain($"Positions as at: {Instant(run.GetProperty("positionsAt").GetDateTimeOffset())}");
        text.ShouldContain("Trades booked and not delivered by the custodian 1");
        text.ShouldContain("BETA BETA Holdings 0 40 -40 -40");
        text.ShouldContain("ACME ACME Holdings 100 110 -10 -10");
        text.ShouldContain("GAMMA GAMMA Holdings 5 5");
        text.ShouldNotContain("No reconciliation of this account was run on");
    }

    [Test]
    public async Task WithoutARun_ItPrintsTheNewestOfTwo_AndWithOne_ThatRun()
    {
        var world = await WorldAsync();
        await TransferHttp.PullAndProcessAsync();
        var older = await RunAsync(world);
        Deliver(world, 100m);
        await TransferHttp.PullAndProcessAsync();
        var newer = await RunAsync(world);

        var newest = await GenerateAsync(world.Tenant.PublicId,
            await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId }));
        var named = await GenerateAsync(world.Tenant.PublicId,
            await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId, reconciliationId = older }));

        newest.ShouldContain($"Run id: {newer}");
        newest.ShouldContain("Status: Agreed");
        newest.ShouldContain("ACME ACME Holdings 100 100");
        named.ShouldContain($"Run id: {older}");
        named.ShouldContain("Status: 1 break");
        named.ShouldContain("ACME ACME Holdings 0 100 -100 -100");
    }

    /// <summary>R9: a later report of the same run is a new execution with the same quantities, counts and times.</summary>
    [Test]
    public async Task ASecondReportOfTheSameRun_AMonthLater_HasTheSameLines()
    {
        var world = await ThreeLinesAsync();
        var runId = await RunAsync(world);
        var parameters = new { safekeepingAccountId = world.Safekeeping.PublicId, reconciliationId = runId };
        var now = DateTimeOffset.UtcNow;

        var first = await GenerateAsync(world.Tenant.PublicId, await QueueAsync(world.TenantAdmin, parameters), now);
        await OrderHttp.ChangeHoldingAsync(world.AccountId, world.InstrumentId, 0.5m, 12.5m);
        var second = await GenerateAsync(world.Tenant.PublicId, await QueueAsync(world.TenantAdmin, parameters), now.AddDays(31));

        static string WithoutGenerated(string text) => Regex.Replace(text, @"Generated: \S+ \S+ UTC", "");
        WithoutGenerated(second).ShouldBe(WithoutGenerated(first));
        second.ShouldContain($"Generated: {Instant(now.AddDays(31))}");
    }

    [Test]
    public async Task ARunWithNoPositions_IsSucceeded_AndSaysSo()
    {
        var world = await WorldAsync();
        await RunAsync(world);

        var text = await GenerateAsync(world.Tenant.PublicId,
            await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId }));

        text.ShouldContain("Status: No positions yet");
        text.ShouldContain("The custodian's positions of this account have never been read, so nothing was compared.");
        text.ShouldContain("Custodian feed Never read");
        text.ShouldNotContain("2. Breaks");
    }

    /// <summary>R12, R11: the newest run of an inactive account printed on a later day says both.</summary>
    [Test]
    public async Task TheNewestRunOfAnInactiveAccount_PrintedTheNextDay_SaysSo()
    {
        var world = await WorldAsync();
        await RunAsync(world);
        await DisableAccountAsync(world.Safekeeping.Id);
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1);

        var text = await GenerateAsync(world.Tenant.PublicId,
            await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId }), tomorrow);

        text.ShouldContain($"{world.Safekeeping.AccountNumber}, USD (inactive)");
        text.ShouldContain(
            $"No reconciliation of this account was run on {tomorrow.UtcDateTime:yyyy-MM-dd}. This is the newest run.");
    }

    /// <summary>R9: generation writes its file and the status of its execution, and starts no run.</summary>
    [Test]
    public async Task TheGeneration_StoresNoRun()
    {
        var world = await ThreeLinesAsync();
        await RunAsync(world);
        var executionId = await QueueAsync(world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId });

        await GenerateAsync(world.Tenant.PublicId, executionId);

        (await RunCountAsync(world.Tenant.Id)).ShouldBe(1);
        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ResultKey is null, row.ErrorMessage).ShouldBe(("Succeeded", false, (string?)null));
        using var json = JsonDocument.Parse(row.Parameters);
        json.RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(["safekeepingAccountId"]);
    }
}
