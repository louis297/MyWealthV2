using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Reports;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeDb;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeWorld;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;

namespace MyWealthV2.Application.FunctionalTests.Fees;

/// <summary>Fee-income-report R1, R3, R19, §8.1: who reads fee income, of which accounts, for which period, and that
/// one firm's fee income holds nothing of another's.</summary>
[Parallelizable]
public class FeeIncomeAccessTests : TestBase
{
    private static readonly string Quarter = FeeIncomeHttp.Range(From, To);

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await FeeIncomeHttp.Send(null, Quarter);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task ACustomer_Is403()
    {
        var (_, _, customer, _) = await AccountHttp.SignInTenantAdmin();

        var response = await FeeIncomeHttp.Send((await TestApp.IssueAccessTokenAsync(customer)).AccessToken, Quarter);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task EachPeriodThatCannotBeRead_Is400AtItsField()
    {
        var (_, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var lastFinal = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);
        async Task<Dictionary<string, string[]>> ErrorsAsync(string query) => await CustodialHttp.ErrorsAsync(await FeeIncomeHttp.Send(token, query));

        (await ErrorsAsync("?to=2026-09-30")).ShouldBeError("From", "From is required.");
        (await ErrorsAsync("?from=2026-07-01")).ShouldBeError("To", "To is required.");
        (await ErrorsAsync("?from=1 July&to=2026-09-30")).ShouldBeError("From", "From must be a date as yyyy-MM-dd.");
        (await ErrorsAsync("?from=2026-07-01&to=30 September")).ShouldBeError("To", "To must be a date as yyyy-MM-dd.");
        (await ErrorsAsync(FeeIncomeHttp.Range(From, lastFinal.AddDays(1)))).ShouldBeError(
            "To", "Fee income can be read only up to the day before yesterday.");
        (await ErrorsAsync(FeeIncomeHttp.Range(To, From))).ShouldBeError("From", "From must not be after To.");
        (await ErrorsAsync(FeeIncomeHttp.Range(new DateOnly(2025, 9, 29), To))).ShouldBeError("From", "A period covers at most 366 days.");

        (await FeeIncomeHttp.GetAsync(token, new DateOnly(2025, 9, 30), To)).GetProperty("dayCount").GetInt32().ShouldBe(366);
        (await FeeIncomeHttp.GetAsync(token, lastFinal, lastFinal)).GetProperty("dayCount").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task ASystemAdmin_MustNameTheTenant_AndAnUnknownOneIs404_AndATenantAdminOrAnAdviserNamingOneIs400()
    {
        var (tenant, adviser, _, adminTokens) = await AccountHttp.SignInTenantAdmin();
        var admin = await AccountHttp.SignInSystemAdmin();

        (await CustodialHttp.ErrorsAsync(await FeeIncomeHttp.Send(admin.AccessToken, Quarter))).Keys.ShouldBe(["TenantId"]);
        (await FeeIncomeHttp.Send(admin.AccessToken, $"{Quarter}&tenantId={Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var item = await FeeIncomeHttp.GetAsync(admin.AccessToken, $"{Quarter}&tenantId={tenant.PublicId}");
        item.GetProperty("reportingCurrency").GetString().ShouldBe("NZD");

        foreach (var token in new[] { adminTokens.AccessToken, (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken })
        {
            (await CustodialHttp.ErrorsAsync(await FeeIncomeHttp.Send(token, $"{Quarter}&tenantId={tenant.PublicId}"))).Keys.ShouldBe(["TenantId"]);
        }
    }

    /// <summary>§8.1: the item of the TenantAdmin of §1.1, and the same for a SystemAdmin who names the Tenant.</summary>
    [Test]
    public async Task ATenantAdmin_ReadsTheFirmOfTheWorkedExample()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        var admin = await AccountHttp.SignInSystemAdmin();

        var item = await FeeIncomeHttp.GetAsync(world.Token, Quarter);

        (item.GetProperty("reportingCurrency").GetString(), item.GetProperty("from").GetString(), item.GetProperty("to").GetString(),
                item.GetProperty("dayCount").GetInt32())
            .ShouldBe(("NZD", "2026-07-01", "2026-09-30", 92));
        Amounts(item).ShouldBe([1_688.50m, 50.00m, 1_555.56m, 1_456.31m, 50.00m, 100.00m, 76.25m, 1_532.56m]);
        var usd = item.GetProperty("currencies")[1];
        usd.GetProperty("currency").GetString().ShouldBe("USD");
        (usd.GetProperty("collectedToDate").GetDecimal(), usd.GetProperty("takenToDate").GetDecimal()).ShouldBe((164.00m, 176.50m));
        var start = usd.GetProperty("startRate");
        (start.GetProperty("status").GetString(), start.GetProperty("fx").GetProperty("rate").GetDecimal(),
                start.GetProperty("fx").GetProperty("date").GetString(), start.GetProperty("fx").GetProperty("source").GetString())
            .ShouldBe(("Folded", 1.65m, "2026-06-30", "Frankfurter"));
        item.GetProperty("currencies")[0].GetProperty("endRate").GetProperty("fx").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("byAdviser").EnumerateArray().Select(entry => (entry.GetProperty("adviserId").GetGuid(), entry.GetProperty("customers").GetInt32()))
            .ShouldBe([(world.Ann.PublicId, 1), (world.Ben.PublicId, 1)]);
        item.GetProperty("byCustomer").EnumerateArray().Select(entry => entry.GetProperty("customerId").GetGuid())
            .ShouldBe([world.Amy.PublicId, world.Bea.PublicId]);
        var august = item.GetProperty("charges")[2];
        (august.GetProperty("month").GetString(), august.GetProperty("currency").GetString(), august.GetProperty("count").GetInt32(),
                august.GetProperty("unpaid").GetDecimal())
            .ShouldBe(("2026-08", "NZD", 2, 100.00m));
        (item.GetProperty("notAccruedAccounts").GetInt32(), item.GetProperty("incompleteAccruals").GetInt32()).ShouldBe((0, 0));

        var system = await FeeIncomeHttp.GetAsync(admin.AccessToken, $"{Quarter}&tenantId={world.Tenant.PublicId}");
        Amounts(system).ShouldBe(Amounts(item));
        system.GetProperty("byAdviser").GetArrayLength().ShouldBe(2);
    }

    /// <summary>R1, R13: an Adviser reads the Customers assigned to them now, with no entry per Adviser.</summary>
    [Test]
    public async Task AnAdviser_ReadsTheirOwnCustomers()
    {
        var world = await FeeIncomeWorld.CreateAsync();

        var item = await FeeIncomeHttp.GetAsync((await TestApp.IssueAccessTokenAsync(world.Ann)).AccessToken, Quarter);

        Amounts(item).ShouldBe([1_228.50m, 0.00m, 1_095.56m, 1_096.31m, 0.00m, 0.00m, 76.25m, 1_172.56m]);
        item.GetProperty("byAdviser").GetArrayLength().ShouldBe(0);
        item.GetProperty("byCustomer").EnumerateArray().Select(entry => entry.GetProperty("customerId").GetGuid()).ShouldBe([world.Amy.PublicId]);
        item.GetRawText().ShouldNotContain(world.Bea.PublicId.ToString());
    }

    [Test]
    public async Task OneFirmsFeeIncome_HoldsNothingOfAnotherFirm()
    {
        var world = await FeeIncomeWorld.CreateAsync();
        var (south, southAdviser, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example",
            adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var southAccount = await OpenAsync(southTokens.AccessToken, southCustomer.PublicId, "NZD", "S1");
        await MakeCustodialAsync(southAccount, D(6, 1));
        var southCharge = await ChargeAsync(southAccount, D(7, 1), D(7, 31), 77.00m, Run(8, 2));
        await CollectAsync(southCharge, 77.00m, Run(8, 2));

        var north = await FeeIncomeHttp.GetAsync(world.Token, Quarter);
        var southItem = await FeeIncomeHttp.GetAsync(southTokens.AccessToken, Quarter);

        Amounts(north)[3].ShouldBe(1_456.31m);
        var text = north.GetRawText();
        foreach (var id in new[] { southAccount, southCustomer.PublicId, southAdviser.PublicId, southCharge })
        {
            text.ShouldNotContain(id.ToString());
        }

        Amounts(southItem).ShouldBe([0m, 0m, 77.00m, 77.00m, 0m, 0m, 0m, 77.00m]);
        southItem.GetRawText().ShouldNotContain(world.Amy.PublicId.ToString());
        (await CustodialHttp.ErrorsAsync(await FeeIncomeHttp.Send(world.Token, $"{Quarter}&tenantId={south.PublicId}")))
            .Keys.ShouldBe(["TenantId"]);
    }

    /// <summary>The eight amounts of the item, in the order of R11.</summary>
    private static decimal?[] Amounts(JsonElement item)
    {
        var amounts = item.GetProperty("amounts");
        string[] names = ["accrued", "unpaidAtStart", "billed", "collected", "waived", "unpaidAtEnd", "tradeFees", "taken"];
        return names
            .Select(name => FeeIncomeHttp.Amount(amounts, name))
            .ToArray();
    }
}
