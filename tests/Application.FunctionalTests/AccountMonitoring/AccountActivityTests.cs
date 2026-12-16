using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R1, R35: <c>GET /users/customers/{customerId}/account-activity</c>.</summary>
[Parallelizable]
public class AccountActivityTests : TestBase
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Path(Guid customer) => $"/users/customers/{customer}/account-activity";

    [Test]
    public async Task TheActivity_SumsTheDepositsOf365Days_PerCurrencyAndFolded_BesideTheExpectation_WithThePayers()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var nzd = await CustodialHttp.OpenCustodialAsync(admin, customer, currency: "NZD");
        var usd = await CustodialHttp.OpenCustodialAsync(admin, customer, "US dollars", "USD");
        await ValuationHttp.AddRateAsync("USD", "NZD", Today.AddDays(-1), 1.60m);
        var first = await MonitoringFacts.DepositAsync(nzd, 20000.00m, "LEEWORTHY J", "12-3456-789-1111", Today.AddDays(-10));
        await MonitoringFacts.DepositAsync(nzd, 5000.00m, "RIVERS S", "12-3456-789-4410", Today.AddDays(-5));
        await MonitoringFacts.DepositAsync(usd, 1000.00m, "LEEWORTHY J", "12-3456-789-1111", Today.AddDays(-1));
        await MonitoringFacts.DepositAsync(nzd, 99999.00m, "LEEWORTHY J", "12-3456-789-1111", Today.AddDays(-365));
        var recalled = await MonitoringFacts.DepositAsync(nzd, 7777.00m, "LEEWORTHY J", "12-3456-789-1111", Today);
        await MonitoringFacts.RecallAsync(recalled);
        var masked = await MonitoringFacts.PayerAccountOfAsync(first);

        var activity = await MonitoringHttp.GetAsync(admin, Path(customer));

        activity.GetProperty("from").GetString().ShouldBe(Today.AddDays(-364).ToString("yyyy-MM-dd"));
        activity.GetProperty("to").GetString().ShouldBe(Today.ToString("yyyy-MM-dd"));
        activity.GetProperty("expectedDeposits").GetProperty("currency").GetString().ShouldBe("NZD");
        activity.GetProperty("expectedDeposits").GetProperty("amount").GetDecimal().ShouldBe(60000m);
        activity.GetProperty("submission").GetInt32().ShouldBe(1);
        JsonSerializer.Serialize(activity.GetProperty("deposits")).ShouldBe(
            """{"count":3,"byCurrency":[{"currency":"NZD","amount":25000.00},{"currency":"USD","amount":1000.00}],"folded":{"currency":"NZD","amount":26600.00,"complete":true}}""");
        var payers = activity.GetProperty("payers").EnumerateArray().ToList();
        payers.Count.ShouldBe(2);
        payers[0].GetProperty("name").GetString().ShouldBe("LEEWORTHY J");
        payers[0].GetProperty("account").GetString().ShouldBe(masked);
        payers[0].GetProperty("deposits").GetInt32().ShouldBe(2);
        payers[0].GetProperty("lastOn").GetString().ShouldBe(Today.AddDays(-1).ToString("yyyy-MM-dd"));
        payers[1].GetProperty("name").GetString().ShouldBe("RIVERS S");
        JsonSerializer.Serialize(activity.GetProperty("alerts")).ShouldBe("""{"open":0,"closed":0}""");
        activity.GetProperty("checkedThrough").ValueKind.ShouldBe(JsonValueKind.String);
    }

    [Test]
    public async Task ThePayouts_AreThosePostedAndNotReturned()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var account = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, currency: "NZD");
        await MonitoringFacts.DepositAsync(account, 1000.00m, "LEEWORTHY J");
        (await CustodialHttp.WithdrawAsync(account, 100.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await WithdrawalDb.InsertAsync(account, 50.00m, WithdrawalStatus.Returned);

        var activity = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, Path(world.Customer.PublicId));

        JsonSerializer.Serialize(activity.GetProperty("payouts")).ShouldBe("""{"count":1,"byCurrency":[{"currency":"NZD","amount":100.00}]}""");
    }

    [Test]
    public async Task TheTransfers_CountTheTransactionsInAndOut_AndThoseThatChangeTheOwner()
    {
        var world = await TransferWorld.CreateAsync(holding: 0m);
        var body = world.Body("In", 100m);
        body["changesBeneficialOwner"] = true;
        var id = await TransferHttp.RequestAsync(world.Adviser, body);
        (await TransferHttp.ActAsync(world.TenantAdmin, id, "approve")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await TransferHttp.SendAsync();
        world.AddConfirmation(id);
        await TransferHttp.PullAndProcessAsync();

        var activity = await MonitoringHttp.GetAsync(world.TenantAdmin, Path(world.Customer.PublicId));

        JsonSerializer.Serialize(activity.GetProperty("inKindTransfers")).ShouldBe("""{"in":1,"out":0,"changingOwner":1}""");
    }

    [Test]
    public async Task TwentyPayersAtMost_TheOneWithTheMostDepositsFirst()
    {
        var world = await NominatedWorld.CreateAsync();
        var account = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, currency: "NZD");
        var clientMoney = await BankFeedHttp.ClientMoneyAccountAsync(world.Tenant.Id, "NZD");
        var reference = await BankFeedHttp.DepositReferenceAsync(account);
        for (var payer = 0; payer < 21; payer++)
        {
            BankFeedHttp.Feed.AddReceipt(clientMoney.AccountNumber, 10m, "NZD", reference, $"PAYER {payer:00}", $"00-0000-000-{payer:0000}");
        }

        BankFeedHttp.Feed.AddReceipt(clientMoney.AccountNumber, 10m, "NZD", reference, "PAYER 07", "00-0000-000-0007");
        await BankFeedHttp.RunAsync();

        var payers = (await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, Path(world.Customer.PublicId)))
            .GetProperty("payers").EnumerateArray().ToList();

        payers.Count.ShouldBe(20);
        payers[0].GetProperty("name").GetString().ShouldBe("PAYER 07");
        payers[0].GetProperty("deposits").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task ACustomerWithNoApprovedRecord_HasNoExpectation_AndNoFold_AndAnAdviserReadsNoAlerts()
    {
        var world = await NominatedWorld.CreateAsync();
        await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var adviserRead = await MonitoringHttp.GetAsync(world.AdviserToken.AccessToken, Path(world.Customer.PublicId));
        var adminRead = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, Path(world.Customer.PublicId));

        adviserRead.GetProperty("expectedDeposits").ValueKind.ShouldBe(JsonValueKind.Null);
        adviserRead.GetProperty("submission").ValueKind.ShouldBe(JsonValueKind.Null);
        adviserRead.GetProperty("deposits").GetProperty("folded").ValueKind.ShouldBe(JsonValueKind.Null);
        adviserRead.TryGetProperty("alerts", out _).ShouldBeFalse();
        JsonSerializer.Serialize(adminRead.GetProperty("alerts")).ShouldBe("""{"open":1,"closed":0}""");
    }

    [Test]
    public async Task AnotherAdvisersCustomer_ACustomerOfAnotherTenant_AndAnIdThatIsNoCustomer_Are404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        (await MonitoringHttp.Send(HttpMethod.Get, Path(north.OtherCustomer.PublicId), north.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MonitoringHttp.Send(HttpMethod.Get, Path(north.Customer.PublicId), south.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MonitoringHttp.Send(HttpMethod.Get, Path(north.Adviser.PublicId), north.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ACustomerAndASystemAdmin_Get403_AndNoBearerIs401WithoutRedirect()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await Tenants.TenantHttp.SignInSystemAdmin()).AccessToken;

        (await MonitoringHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), world.CustomerToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MonitoringHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), system)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var anonymous = await MonitoringHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), null);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
    }
}
