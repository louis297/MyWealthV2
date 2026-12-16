using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R10, R16: <c>PayerName</c>, the payer of a deposit does not hold the Customer's name. The
/// approval fixture's Customer is "Jordan Fixture".</summary>
[Parallelizable]
public class PayerNameRuleTests : TestBase
{
    private static async Task<(NominatedWorld World, Guid Account)> WorldAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var account = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, currency: "NZD");
        return (world, account);
    }

    private static async Task<List<Domain.Entities.MonitoringAlert>> PayerAlertsAsync(Guid customer) =>
        (await MonitoringDb.AlertsAsync(customer)).Where(alert => alert.Rule == MonitoringRule.PayerName).ToList();

    [Test]
    public async Task ADepositFromAPayerWithAnotherName_RaisesOneAlert_WithThePayerAndTheAmount()
    {
        var (world, account) = await WorldAsync();
        var deposit = await MonitoringFacts.DepositAsync(account, 5000.00m, "RIVERS S", "12-3456-7894410-00", new DateOnly(2027, 1, 11));

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alert = (await PayerAlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        var item = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{alert.PublicId}");
        item.GetProperty("subject").GetProperty("kind").GetString().ShouldBe("Transaction");
        item.GetProperty("subject").GetProperty("id").GetGuid().ShouldBe(deposit);
        item.GetProperty("accountId").GetGuid().ShouldBe(account);
        item.GetProperty("band").GetString().ShouldBe("Low");
        var masked = await MonitoringFacts.PayerAccountOfAsync(deposit);
        masked.ShouldNotBeNull().ShouldEndWith("4410");
        JsonSerializer.Serialize(item.GetProperty("detail")).ShouldBe(
            $$"""{"payerName":"RIVERS S","payerAccount":"{{masked}}","amount":5000.00,"currency":"NZD","valueDate":"2027-01-11","earlierDeposits":0,"firstPaymentLinkOpen":false}""");
    }

    [TestCase("FIXTURE J")]
    [TestCase("j fixture-rivers")]
    public async Task ADepositFromAPayerThatHoldsTheName_RaisesNothing(string payer)
    {
        var (world, account) = await WorldAsync();
        await MonitoringFacts.DepositAsync(account, 100m, payer);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        (await PayerAlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ADepositWithNoPayerName_RaisesTheAlert_WithPayerNameNull()
    {
        var (world, account) = await WorldAsync();
        await MonitoringFacts.DepositAsync(account, 100m, payerName: null);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alert = (await PayerAlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        using var detail = JsonDocument.Parse(alert.DetailJson!);
        detail.RootElement.GetProperty("payerName").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ASecondDepositOfThePayer_CountsTheEarlierOne()
    {
        var (world, account) = await WorldAsync();
        await MonitoringFacts.DepositAsync(account, 100m, "RIVERS S", "12-3456-7894410-00");
        await MonitoringDb.CheckAsync(world.Tenant.Id);
        await MonitoringFacts.DepositAsync(account, 200m, "Rivers, S.", "12-3456-7894410-00");
        await MonitoringFacts.DepositAsync(account, 300m, "RIVERS S", "12-3456-7890001-00");

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var earlier = (await PayerAlertsAsync(world.Customer.PublicId))
            .Select(alert => JsonDocument.Parse(alert.DetailJson!).RootElement.GetProperty("earlierDeposits").GetInt32())
            .ToList();
        earlier.ShouldBe([0, 1, 0]);
    }

    [Test]
    public async Task AnOpenLinkByFirstPayment_IsInTheDetail()
    {
        var (world, account) = await WorldAsync();
        await MonitoringFacts.AddOpenFirstPaymentLinkAsync(world.Customer.PublicId);
        await MonitoringFacts.DepositAsync(account, 100m, "RIVERS S");

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alert = (await PayerAlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        JsonDocument.Parse(alert.DetailJson!).RootElement.GetProperty("firstPaymentLinkOpen").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ACustomerWithNoApprovedRecord_RaisesNoPayerName()
    {
        var world = await NominatedWorld.CreateAsync();
        await ClientMoneyAccounts.ClientMoneyHttp.EnsureActiveForCustomerAsync(world.OtherCustomer.PublicId, "USD");
        var account = await MonitoringDb.InsertCustodialAccountAsync(world.OtherCustomer.PublicId);
        await MonitoringFacts.DepositAsync(account, 100m, "RIVERS S");

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        (await PayerAlertsAsync(world.OtherCustomer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task WhilePayerNameIsOffTheList_ADepositRaisesNoPayerName()
    {
        var (world, account) = await WorldAsync();
        await MonitoringDb.SetMonitoringAsync(world.Tenant.Id, [MonitoringRule.ExpectedDeposits, MonitoringRule.InAndOut]);
        await MonitoringFacts.DepositAsync(account, 100m, "RIVERS S");

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        (await PayerAlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }
}
