using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R6, R37: an alert stops nothing, and a Customer reads nothing of account monitoring.</summary>
[Parallelizable]
public class MonitoringStopsNothingTests : TestBase
{
    /// <summary>The Customer of a transfer world with an open alert of every rule and an open suspicion record.</summary>
    private static async Task<TransferWorld> WatchedWorldAsync()
    {
        var world = await TransferWorld.CreateAsync();
        var deposit = await MonitoringHttp.IdAsync(await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 100m));
        var withdrawal = await WithdrawalDb.InsertAsync(world.AccountId, 10m, WithdrawalStatus.Requested);
        var transfer = await world.RequestAsync();
        var alerts = new List<Guid>
        {
            await MonitoringFixture.RaiseAlertAsync(MonitoringRule.PayerName, deposit),
            await MonitoringFixture.RaiseAlertAsync(MonitoringRule.ExpectedDeposits, deposit),
            await MonitoringFixture.RaiseAlertAsync(MonitoringRule.InAndOut, withdrawal.PublicId),
            await MonitoringFixture.RaiseAlertAsync(MonitoringRule.NewPayee, withdrawal.PublicId),
            await MonitoringFixture.RaiseAlertAsync(MonitoringRule.OwnerChange, transfer),
            await MonitoringHttp.RaisedAsync(world.Adviser, world.Customer.PublicId)
        };
        var record = await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", world.TenantAdmin, new
        {
            customerId = world.Customer.PublicId,
            formedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            grounds = "Sample grounds.",
            alerts
        });
        record.StatusCode.ShouldBe(HttpStatusCode.Created);
        return world;
    }

    [Test]
    public async Task ACustomerWithOpenAlertsOfEveryRuleAndASuspicionRecord_LosesNoFlow()
    {
        var world = await WatchedWorldAsync();

        (await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 500m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await OrderHttp.PlaceAsync(world.Adviser, world.AccountId, world.InstrumentId, "Buy", 1m)).ShouldNotBe(Guid.Empty);
        (await CustodialHttp.WithdrawAsync(world.AccountId, 50m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.RequestAsync("In", 5m)).ShouldNotBe(Guid.Empty);
        (await CustodialHttp.OpenCustodialAsync(world.TenantAdmin, world.Customer.PublicId, "Second portfolio")).ShouldNotBe(Guid.Empty);
        (await MonitoringHttp.IdsAsync(world.TenantAdmin, "/monitoring-alerts?status=Open")).Length.ShouldBe(6);
    }

    [Test]
    public async Task TheCustomer_ReadsNothingOfIt_AndEveryRouteOfItIs403ForTheCustomer()
    {
        var world = await WatchedWorldAsync();
        var customer = world.Customer.PublicId;
        var token = world.CustomerToken;

        var mine = JsonSerializer.Serialize(await MonitoringHttp.GetAsync(token, "/users/me/due-diligence"));
        foreach (var word in new[] { "alert", "Alert", "suspicion", "Suspicion", "monitoring", "Monitoring" })
        {
            mine.ShouldNotContain(word);
        }

        var routes = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Get, "/monitoring-alerts", null),
            (HttpMethod.Get, $"/monitoring-alerts/{Guid.NewGuid()}", null),
            (HttpMethod.Post, "/monitoring-alerts", new { customerId = customer, note = "A note." }),
            (HttpMethod.Post, "/monitoring-alerts/close", new { alerts = new[] { Guid.NewGuid() }, outcome = "Explained", note = "N" }),
            (HttpMethod.Get, "/suspicion-records", null),
            (HttpMethod.Get, $"/suspicion-records/{Guid.NewGuid()}", null),
            (HttpMethod.Post, "/suspicion-records", new { customerId = customer, formedOn = "2026-12-16", grounds = "G" }),
            (HttpMethod.Post, $"/suspicion-records/{Guid.NewGuid()}/decide", new { decision = "NotReported", note = "N", rowVersion = "x" }),
            (HttpMethod.Get, $"/users/customers/{customer}/account-activity", null)
        };
        foreach (var (method, path, body) in routes)
        {
            (await MonitoringHttp.Send(method, path, token, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
        }
    }

    [Test]
    public async Task TheCustomerItem_AndTheCustomerList_HoldNothingOfIt_ForAnyStaff()
    {
        var world = await WatchedWorldAsync();

        foreach (var token in new[] { world.TenantAdmin, world.Adviser })
        {
            var item = JsonSerializer.Serialize(await MonitoringHttp.GetAsync(token, $"/users/customers/{world.Customer.PublicId}"));
            var list = JsonSerializer.Serialize(await MonitoringHttp.GetAsync(token, "/users/customers"));
            foreach (var text in new[] { item, list })
            {
                text.ShouldNotContain("lert");
                text.ShouldNotContain("uspicion");
                text.ShouldNotContain("onitoring");
            }
        }
    }
}
