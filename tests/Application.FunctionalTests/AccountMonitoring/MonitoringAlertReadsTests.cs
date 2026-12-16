using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R1, R9, R34: <c>GET /monitoring-alerts</c> and <c>GET /monitoring-alerts/{id}</c>.</summary>
[Parallelizable]
public class MonitoringAlertReadsTests : TestBase
{
    private static async Task<Guid> DepositAsync(NominatedWorld world, Guid customerId, decimal amount = 500m)
    {
        var account = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, customerId, currency: "NZD");
        var funded = await CustodialHttp.FundAsync(world.TenantAdmin.AccessToken, account, amount);
        return await MonitoringHttp.IdAsync(funded);
    }

    [Test]
    public async Task TheList_HoldsTheAlertsOfTheFirm_TheOneRaisedFirstAtTheTop()
    {
        var world = await NominatedWorld.CreateAsync();
        var first = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var second = await MonitoringHttp.RaisedAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var third = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var list = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, "/monitoring-alerts");

        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ShouldBe([first, second, third]);
        list.GetProperty("totalCount").GetInt32().ShouldBe(3);
        list.GetProperty("page").GetInt32().ShouldBe(1);
        list.GetProperty("pageSize").GetInt32().ShouldBe(20);
        (await MonitoringHttp.IdsAsync(world.SecondTenantAdmin.AccessToken, "/monitoring-alerts?page=2&pageSize=2")).ShouldBe([third]);
    }

    [Test]
    public async Task TheFilters_StatusRuleAndCustomer_KeepWhatTheyName()
    {
        var world = await NominatedWorld.CreateAsync();
        var deposit = await DepositAsync(world, world.Customer.PublicId);
        var byHand = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var payer = await MonitoringFixture.RaiseAlertAsync(MonitoringRule.PayerName, deposit);
        var other = await MonitoringHttp.RaisedAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var token = world.TenantAdmin.AccessToken;

        (await MonitoringHttp.IdsAsync(token, "/monitoring-alerts?status=Open")).ShouldBe([byHand, payer, other]);
        (await MonitoringHttp.IdsAsync(token, "/monitoring-alerts?status=Closed")).ShouldBeEmpty();
        (await MonitoringHttp.IdsAsync(token, "/monitoring-alerts?status=Open,Closed")).ShouldBe([byHand, payer, other]);
        (await MonitoringHttp.IdsAsync(token, "/monitoring-alerts?rule=PayerName")).ShouldBe([payer]);
        (await MonitoringHttp.IdsAsync(token, "/monitoring-alerts?rule=RaisedByPerson,NewPayee")).ShouldBe([byHand, other]);
        (await MonitoringHttp.IdsAsync(token, $"/monitoring-alerts?customerId={world.OtherCustomer.PublicId}")).ShouldBe([other]);
        (await MonitoringHttp.IdsAsync(token, $"/monitoring-alerts?customerId={world.Adviser.PublicId}")).ShouldBeEmpty();
        (await MonitoringHttp.IdsAsync(token, $"/monitoring-alerts?customerId={Guid.NewGuid()}")).ShouldBeEmpty();
    }

    [TestCase("status=Waiting", "Status", "Status must name one or more of Open and Closed, comma-separated.")]
    [TestCase("status=open", "Status", "Status must name one or more of Open and Closed, comma-separated.")]
    [TestCase("rule=LargeAmount", "Rule", "Rule must name one or more of PayerName, ExpectedDeposits, InAndOut, NewPayee, OwnerChange and RaisedByPerson, comma-separated.")]
    public async Task AnUnknownName_IsRefused(string query, string field, string message)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await MonitoringHttp.Send(HttpMethod.Get, $"/monitoring-alerts?{query}", world.TenantAdmin.AccessToken);

        (await MonitoringHttp.ErrorsAsync(response, field)).ShouldBe([message]);
    }

    [Test]
    public async Task TheItemOfAnAlertOfARule_HasItsSubjectItsBandAndItsDetail()
    {
        var world = await NominatedWorld.CreateAsync();
        var deposit = await DepositAsync(world, world.Customer.PublicId);
        var id = await MonitoringFixture.RaiseAlertAsync(
            MonitoringRule.ExpectedDeposits, deposit, """{"received":175000.00,"complete":true}""", RiskBand.Medium);

        var item = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{id}");

        item.GetProperty("rule").GetString().ShouldBe("ExpectedDeposits");
        item.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(world.Customer.PublicId);
        item.GetProperty("subject").GetProperty("kind").GetString().ShouldBe("Transaction");
        item.GetProperty("subject").GetProperty("id").GetGuid().ShouldBe(deposit);
        item.GetProperty("accountId").ValueKind.ShouldBe(JsonValueKind.String);
        item.GetProperty("band").GetString().ShouldBe("Medium");
        item.GetProperty("detail").GetProperty("received").GetDecimal().ShouldBe(175000.00m);
        item.GetProperty("detail").GetProperty("complete").GetBoolean().ShouldBeTrue();
        item.GetProperty("raisedBy").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        item.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["id", "customer", "accountId", "rule", "status", "raisedAt", "raisedBy", "note", "subject", "band", "detail", "closed",
             "reviewReason", "suspicionRecords"],
            ignoreOrder: true);
    }

    [Test]
    public async Task AnAdviser_ASystemAdminAndACustomer_Get403_AndNoBearerIs401WithoutRedirect()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await MonitoringHttp.RaisedAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var system = (await Tenants.TenantHttp.SignInSystemAdmin()).AccessToken;

        foreach (var token in new[] { world.AdviserToken.AccessToken, system, world.CustomerToken.AccessToken })
        {
            (await MonitoringHttp.Send(HttpMethod.Get, "/monitoring-alerts", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await MonitoringHttp.Send(HttpMethod.Get, $"/monitoring-alerts/{id}", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await MonitoringHttp.Send(HttpMethod.Get, $"/monitoring-alerts/{id}", null);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task AnAlertOfAnotherTenant_AndAnUnknownId_Are404_AndTheListHoldsTheCallersTenantOnly()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var northAlert = await MonitoringHttp.RaisedAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId);
        var southAlert = await MonitoringHttp.RaisedAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId);

        (await MonitoringHttp.Send(HttpMethod.Get, $"/monitoring-alerts/{northAlert}", south.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MonitoringHttp.Send(HttpMethod.Get, $"/monitoring-alerts/{Guid.NewGuid()}", north.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MonitoringHttp.IdsAsync(south.TenantAdmin.AccessToken, "/monitoring-alerts")).ShouldBe([southAlert]);
        (await MonitoringHttp.IdsAsync(south.TenantAdmin.AccessToken, $"/monitoring-alerts?customerId={north.Customer.PublicId}"))
            .ShouldBeEmpty();
    }
}
