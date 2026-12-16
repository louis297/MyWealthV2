using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R11, R16, §4.3: <c>ExpectedDeposits</c>, the deposits of 365 days against a share of the
/// expected deposits of the approved submission. The approved world expects 60,000 NZD a year and is rated Low, whose
/// line is 200 %, 120,000.00 NZD.</summary>
[Parallelizable]
public class ExpectedDepositsRuleTests : TestBase
{
    private const string Payer = "LEEWORTHY J";

    private static readonly DateOnly Day = new(2026, 12, 3);

    private static async Task<(NominatedWorld World, Guid Account)> ApprovedAsync(string currency = "NZD")
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var account = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, currency: currency);
        return (world, account);
    }

    private static async Task<List<MonitoringAlert>> ExpectedAlertsAsync(Guid customer) =>
        (await MonitoringDb.AlertsAsync(customer)).Where(alert => alert.Rule == MonitoringRule.ExpectedDeposits).ToList();

    private static JsonElement Detail(MonitoringAlert alert) => JsonDocument.Parse(alert.DetailJson!).RootElement.Clone();

    [Test]
    public async Task TheDepositThatPassesTheLine_RaisesTheAlert_AndSoDoesEachLaterDepositThatLeavesTheSumAboveIt()
    {
        var (world, account) = await ApprovedAsync();
        await MonitoringFacts.DepositAsync(account, 20000.00m, Payer, valueDate: Day.AddDays(-2));
        await MonitoringFacts.DepositAsync(account, 5000.00m, Payer, valueDate: Day.AddDays(-1));
        var deposit = await MonitoringFacts.DepositAsync(account, 150000.00m, Payer, valueDate: Day);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alert = (await ExpectedAlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem();
        var item = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{alert.PublicId}");
        item.GetProperty("subject").GetProperty("id").GetGuid().ShouldBe(deposit);
        var detail = item.GetProperty("detail");
        detail.GetProperty("expected").GetProperty("amount").GetDecimal().ShouldBe(60000m);
        detail.GetProperty("expected").GetProperty("currency").GetString().ShouldBe("NZD");
        detail.GetProperty("submission").GetInt32().ShouldBe(1);
        detail.GetProperty("percent").GetInt32().ShouldBe(200);
        detail.GetProperty("received").GetRawText().ShouldBe("175000.00");
        detail.GetProperty("deposits").GetInt32().ShouldBe(3);
        detail.GetProperty("from").GetString().ShouldBe("2025-12-04");
        detail.GetProperty("to").GetString().ShouldBe("2026-12-03");
        detail.GetProperty("complete").GetBoolean().ShouldBeTrue();
        detail.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["expected", "submission", "percent", "received", "deposits", "from", "to", "complete"]);

        await MonitoringFacts.DepositAsync(account, 100.00m, Payer, valueDate: Day.AddDays(1));
        await MonitoringDb.CheckAsync(world.Tenant.Id);

        (await ExpectedAlertsAsync(world.Customer.PublicId)).Count.ShouldBe(2);
    }

    [Test]
    public async Task ASumAtTheLine_RaisesNothing_AndACentAboveIt_Raises()
    {
        var (world, account) = await ApprovedAsync();
        await MonitoringFacts.DepositAsync(account, 120000.00m, Payer, valueDate: Day);
        await MonitoringDb.CheckAsync(world.Tenant.Id);
        (await ExpectedAlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();

        await MonitoringFacts.DepositAsync(account, 0.01m, Payer, valueDate: Day);
        await MonitoringDb.CheckAsync(world.Tenant.Id);

        Detail((await ExpectedAlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem()).GetProperty("received").GetRawText()
            .ShouldBe("120000.01");
    }

    [TestCase(RiskBand.Medium, 150, "90000.01", true)]
    [TestCase(RiskBand.Medium, 150, "90000.00", false)]
    [TestCase(RiskBand.High, 100, "60000.01", true)]
    [TestCase(RiskBand.High, 100, "60000.00", false)]
    public async Task ThePercentIsThatOfTheBandOfTheApproval(RiskBand band, int percent, string amount, bool raises)
    {
        var (world, account) = await ApprovedAsync();
        await MonitoringDb.SetBandAsync(world.Customer.PublicId, band);
        await MonitoringFacts.DepositAsync(account, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), Payer, valueDate: Day);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var alerts = await ExpectedAlertsAsync(world.Customer.PublicId);
        alerts.Count.ShouldBe(raises ? 1 : 0);
        if (raises)
        {
            Detail(alerts[0]).GetProperty("percent").GetInt32().ShouldBe(percent);
            alerts[0].Band.ShouldBe(band);
        }
    }

    [Test]
    public async Task DepositsOfTwoAccountsInTwoCurrencies_AreFoldedAtTheRateOfEachDay()
    {
        var (world, nzd) = await ApprovedAsync();
        var usd = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "US dollars", "USD");
        await ValuationHttp.AddRateAsync("USD", "NZD", Day.AddDays(-1), 1.60m);
        await ValuationHttp.AddRateAsync("USD", "NZD", Day, 1.70m);
        await MonitoringFacts.DepositAsync(usd, 30000.00m, Payer, valueDate: Day.AddDays(-1));
        await MonitoringFacts.DepositAsync(nzd, 50000.00m, Payer, valueDate: Day);
        await MonitoringFacts.DepositAsync(usd, 20000.00m, Payer, valueDate: Day);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var detail = Detail((await ExpectedAlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem());
        detail.GetProperty("received").GetRawText().ShouldBe("132000.00");
        detail.GetProperty("deposits").GetInt32().ShouldBe(3);
        detail.GetProperty("complete").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ACurrencyWithNoRate_OrARateMoreThan4DaysOlder_IsLeftOut_AndCompleteIsFalse()
    {
        var (world, nzd) = await ApprovedAsync();
        var usd = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "US dollars", "USD");
        await ValuationHttp.AddRateAsync("USD", "NZD", Day.AddDays(-5), 1.60m);
        await MonitoringFacts.DepositAsync(usd, 100000.00m, Payer, valueDate: Day);
        await MonitoringFacts.DepositAsync(nzd, 125000.00m, Payer, valueDate: Day);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        var detail = Detail((await ExpectedAlertsAsync(world.Customer.PublicId)).ShouldHaveSingleItem());
        detail.GetProperty("received").GetRawText().ShouldBe("125000.00");
        detail.GetProperty("deposits").GetInt32().ShouldBe(1);
        detail.GetProperty("complete").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ADepositOutsideThe365Days_AndAReversedDeposit_AreLeftOut()
    {
        var (world, account) = await ApprovedAsync();
        await MonitoringFacts.DepositAsync(account, 100000.00m, Payer, valueDate: Day.AddDays(-365));
        var recalled = await MonitoringFacts.DepositAsync(account, 100000.00m, Payer, valueDate: Day);
        await MonitoringFacts.RecallAsync(recalled);
        await MonitoringFacts.DepositAsync(account, 30000.00m, Payer, valueDate: Day);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        (await ExpectedAlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ARecordThatStatesNoExpectation_RaisesNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var account = await CustodialHttp.OpenCustodialAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, currency: "NZD");
        await MonitoringFacts.DepositAsync(account, 1000000.00m, "FIXTURE J", valueDate: Day);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        (await ExpectedAlertsAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ANewApprovalWithAHigherExpectation_EndsTheAlerts()
    {
        var (world, account) = await ApprovedAsync();
        await MonitoringFacts.DepositAsync(account, 150000.00m, Payer, valueDate: Day);
        await MonitoringDb.CheckAsync(world.Tenant.Id);
        (await ExpectedAlertsAsync(world.Customer.PublicId)).Count.ShouldBe(1);

        var customer = world.Customer.PublicId;
        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, customer);
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.DepositsOf(body)["amount"] = 200000m;
        await DueDiligenceHttp.SaveAsync(world.AdviserToken.AccessToken, customer, body);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);
        await MonitoringFacts.DepositAsync(account, 100.00m, Payer, valueDate: Day);

        await MonitoringDb.CheckAsync(world.Tenant.Id);

        (await ExpectedAlertsAsync(world.Customer.PublicId)).Count.ShouldBe(1);
    }
}
