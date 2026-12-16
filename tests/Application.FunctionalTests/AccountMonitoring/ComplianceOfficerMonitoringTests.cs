using System.Net;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Compliance-role R8, R10: an officer raises an alert by hand, reads and closes alerts, opens and decides a
/// suspicion record, and reads <c>monitoring</c> on the tenant item.</summary>
[Parallelizable]
public class ComplianceOfficerMonitoringTests : TestBase
{
    private const string Officer = "Morgan Reid";

    private static readonly string Today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    [Test]
    public async Task AnOfficer_RaisesAnAlertByHand_ReadsItAndClosesIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);

        var alert = await MonitoringHttp.RaisedAsync(officer, world.OtherCustomer.PublicId);

        (await MonitoringHttp.IdsAsync(officer, "/monitoring-alerts")).ShouldContain(alert);
        var close = await MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts/close", officer,
            new { alerts = new[] { alert }, outcome = "Explained", note = "Payer is the customer's partner." });
        close.StatusCode.ShouldBe(HttpStatusCode.NoContent, await close.Content.ReadAsStringAsync());

        var item = await MonitoringHttp.GetAsync(officer, $"/monitoring-alerts/{alert}");
        item.GetProperty("status").GetString().ShouldBe("Closed");
        item.GetProperty("closed").GetProperty("by").GetProperty("name").GetString().ShouldBe(Officer);
    }

    [Test]
    public async Task AnOfficer_OpensAndDecidesASuspicionRecord()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);

        var id = await MonitoringHttp.IdAsync(await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", officer,
            new { customerId = world.Customer.PublicId, formedOn = Today, grounds = "A deposit far above the expected deposits." }));
        var rowVersion = (await MonitoringHttp.GetAsync(officer, $"/suspicion-records/{id}")).GetProperty("rowVersion").GetString();

        var decide = await MonitoringHttp.Send(HttpMethod.Post, $"/suspicion-records/{id}/decide", officer,
            new { decision = "NotReported", note = "No reasonable grounds once the sale agreement arrived.", rowVersion });

        decide.StatusCode.ShouldBe(HttpStatusCode.NoContent, await decide.Content.ReadAsStringAsync());
        (await MonitoringHttp.GetAsync(officer, $"/suspicion-records/{id}")).GetProperty("status").GetString().ShouldBe("NotReported");
    }

    [Test]
    public async Task AnOfficer_ReadsMonitoringOnTheTenantItem()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);

        var tenant = await MonitoringHttp.GetAsync(officer, $"/tenants/by-code/{world.Tenant.Code}");

        tenant.TryGetProperty("monitoring", out _).ShouldBeTrue();
    }

    [Test]
    public async Task AnAlertOrARecordOfAnotherTenant_Returns404()
    {
        var world = await NominatedWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Co", "south-co");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        var alert = await MonitoringHttp.RaisedAsync(other.TenantAdmin.AccessToken, other.Customer.PublicId);

        (await MonitoringHttp.Send(HttpMethod.Get, $"/monitoring-alerts/{alert}", officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MonitoringHttp.RaiseAsync(officer, other.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
