using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-tax-statements R1, R9, R12, R13, R30, R47 and R49 (docs/features/fund-tax-statements.md): the tax summaries of an
/// Account and the tax years of a fund, by role, with the figures of §1.1 six years early.</summary>
[Parallelizable]
public class FundTaxSummaryRouteTests : TestBase
{
    private static string SummariesPath(Guid accountId, string query = "") => $"/accounts/{accountId}/fund-tax-summaries{query}";

    private static Task<HttpResponseMessage> SendAsync(string? token, string path) => TenantHttp.Send(HttpMethod.Get, path, token);

    private static async Task ShouldRefuseAsync(string token, string path, string field, string? message = null)
    {
        var response = await SendAsync(token, path);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, path);
        var errors = await CustodialHttp.ErrorsAsync(response);
        errors.Keys.ToList().ShouldBe([field], customMessage: path);
        if (message is not null)
        {
            errors[field].ShouldBe([message]);
        }
    }

    private static void ShouldHave(JsonElement item, params (string Field, decimal Value)[] numbers) =>
        numbers.Select(row => (row.Field, Number(item, row.Field))).ShouldBe(numbers.Select(row => (row.Field, (decimal?)row.Value)));

    private static decimal[] Values(JsonElement item) => item.EnumerateObject().Select(field => field.Value.GetDecimal()).ToArray();

    /// <summary>R49: B was taxed at two rates. The same figures are on the read of the fund, with the holder as a file names them.</summary>
    [Test]
    public async Task TheYearOfTheExample_IsReadByAccount_AndByFund()
    {
        var world = await (await YearAsync()).NameAsync();
        var reference = await FundTaxDb.ReferenceAsync(world.B.AccountId);

        var page = await FundChargeHttp.GetAsync(world.Admin, SummariesPath(world.B.AccountId));
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        var b = Items(page).ShouldHaveSingleItem();
        Fields(b).ShouldBe(
        [
            "managedFundId", "managedFundName", "symbol", "accountId", "accountName", "customerId", "customerName", "taxYear", "certificateReference",
            "through", "final", "attributedIncome", "grossTax", "foreignTaxCreditsUsed", "imputationCreditsUsed", "creditsUsed", "netTax",
            "foreignTaxCreditsNotUsed", "zeroRatedIncome", "zeroRatedForeignTaxCredits", "zeroRatedImputationCredits", "exitPayment", "unitsCancelled",
            "unitsIssued", "rateAtYearEnd", "rateChanged", "byRate", "lowerRates", "lines"
        ], ignoreOrder: true);
        (b.GetProperty("managedFundId").GetGuid(), FundHttp.Text(b, "managedFundName"), b.GetProperty("accountId").GetGuid(), FundHttp.Text(b, "accountName"),
            b.GetProperty("customerId").GetGuid(), FundHttp.Text(b, "customerName"))
            .ShouldBe((world.FundId, world.Fund.Fund.Name, world.B.AccountId, "B NZD", world.B.Customer.PublicId, world.B.Customer.Name));
        (b.GetProperty("taxYear").GetInt32(), FundHttp.Text(b, "certificateReference"), FundHttp.Text(b, "through"), b.GetProperty("final").GetBoolean(),
            b.GetProperty("rateChanged").GetBoolean()).ShouldBe((2022, reference, "2022-03-31", true, true));
        ShouldHave(
            b, ("attributedIncome", 2_915.38m), ("grossTax", 720.24m), ("foreignTaxCreditsUsed", 350.05m), ("imputationCreditsUsed", 220.03m),
            ("creditsUsed", 570.08m), ("netTax", 150.16m), ("foreignTaxCreditsNotUsed", 0m), ("zeroRatedIncome", 0m), ("exitPayment", 0m),
            ("unitsCancelled", 152.4096m), ("unitsIssued", 9.4721m), ("rateAtYearEnd", 28m));
        b.GetProperty("byRate").EnumerateArray().Select(Values)
            .ShouldBe([[17.5m, 915m, 160.13m, 170m, -9.87m], [28m, 2_000.38m, 560.11m, 400.08m, 160.03m]]);
        Values(b.GetProperty("lowerRates")).ShouldBe([915m, -9.87m, 170m]);
        var lines = b.GetProperty("lines").EnumerateArray().ToList();
        lines.Select(line => (line.GetProperty("quarter").GetInt32(), Number(line, "netTax"))).ShouldBe([(3, -9.87m), (4, 160.03m)]);
        Fields(lines[0]).ShouldBe(Fields(Items(await FundChargeHttp.GetAsync(world.Admin, $"/accounts/{world.B.AccountId}/fund-tax-lines"))[0]));

        // R47, R30: the tax year of the fund, in the list and as an item.
        var year = Items(await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId))).ShouldHaveSingleItem();
        Fields(year).ShouldBe(
            ["taxYear", "from", "to", "through", "final", "complete", "certificateCount", "totalIncome", "taxPaid", "holdersWithoutIrdNumber"]);
        ShouldHave(year, ("taxYear", 2022m), ("certificateCount", 5m), ("totalIncome", 12_500m), ("taxPaid", 510.43m), ("holdersWithoutIrdNumber", 2m));
        (FundHttp.Text(year, "from"), FundHttp.Text(year, "to"), FundHttp.Text(year, "through"), year.GetProperty("final").GetBoolean())
            .ShouldBe(("2021-12-29", "2022-03-31", "2022-03-31", true));
        var item = await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId, "/2022"));
        ShouldHave(
            item, ("certificateCount", 5m), ("holdersWithoutIrdNumber", 2m), ("totalIncome", 12_500m), ("totalTaxCreditsUsed", 2_025.62m), ("taxPaid", 510.43m),
            ("zeroRatedIncome", 2_006.12m), ("zeroRatedForeignTaxCredits", 140.01m), ("zeroRatedImputationCredits", 158.01m), ("exitedInvestorsTaxPayment", 0m));
        Values(item.GetProperty("lowerRates")).ShouldBe([915m, -9.87m, 170m]);
        (FundHttp.Text(item, "fundIrdNumber"), FundHttp.Text(item, "currency"), FundHttp.Text(item, "periodEnd"), FundHttp.Text(item, "informationDueOn"),
            FundHttp.Text(item, "statementsDueOn"), item.GetProperty("managedFundId").GetGuid())
            .ShouldBe(("049091850", "NZD", "2022-03-31", "2022-05-15", "2022-05-31", world.FundId));
        item.GetProperty("quarters").EnumerateArray()
            .Select(quarter => (quarter.GetProperty("quarter").GetInt32(), FundHttp.Text(quarter, "from"), FundHttp.Text(quarter, "to"), FundHttp.Text(quarter, "status")))
            .ShouldBe([(3, "2021-12-29", "2021-12-31", "Applied"), (4, "2022-01-01", "2022-03-31", "Applied")]);

        // R12, R47: the unit holders, each named as the file will name them, and no IRD number in full.
        var response = await SendAsync(world.Admin, YearsPath(world.FundId, "/2022/unit-holders"));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        new[] { "35901981", "49098576", "136410132" }.ShouldAllBe(number => !content.Contains(number, StringComparison.Ordinal));
        var holders = Items(JsonDocument.Parse(content).RootElement);
        holders.Select(row => FundHttp.Text(row, "customerName")).ShouldBe(world.Holders.Select(holder => holder.Customer.Name).Order(StringComparer.Ordinal));
        var ofB = holders.Single(row => row.GetProperty("accountId").GetGuid() == world.B.AccountId);
        ofB.TryGetProperty("lines", out _).ShouldBeFalse();
        foreach (var field in new[] { "certificateReference", "attributedIncome", "netTax", "byRate", "lowerRates", "rateChanged" })
            ofB.GetProperty(field).GetRawText().ShouldBe(b.GetProperty(field).GetRawText(), field);
        ofB.GetProperty("holder").GetRawText().ShouldBe(
            $$"""{"name":"Bo Example","irdNumber":"****8576","dateOfBirth":"1987-07-22","address":["12 Sample Road","Tauranga 3110"],"country":"NZ","email":"{{world.B.Customer.Email}}","missing":[]}""");
        var ofD = holders.Single(row => row.GetProperty("accountId").GetGuid() == world.D.AccountId).GetProperty("holder");
        (FundHttp.Text(ofD, "name"), FundHttp.Text(ofD, "irdNumber"), FundHttp.Text(ofD, "dateOfBirth"), ofD.GetProperty("missing").GetRawText())
            .ShouldBe(("Delta Example Limited", null, null, """["IrdNumber"]"""));
        var ofE = holders.Single(row => row.GetProperty("accountId").GetGuid() == world.E.AccountId);
        ShouldHave(ofE, ("attributedIncome", 840m), ("grossTax", 0m), ("creditsUsed", 0m), ("zeroRatedIncome", 840m), ("zeroRatedImputationCredits", 70m));

        async Task ShouldListAsync(string query, int totalCount, params TaxHolder[] accounts)
        {
            var list = await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId, $"/2022/unit-holders{query}"));
            Items(list).Select(row => row.GetProperty("accountId").GetGuid()).ShouldBe(accounts.Select(holder => holder.AccountId), ignoreOrder: true, query);
            list.GetProperty("totalCount").GetInt32().ShouldBe(totalCount, query);
        }

        await ShouldListAsync($"?accountId={world.C.AccountId}", 1, world.C);
        await ShouldListAsync("?missing=irdNumber", 2, world.D, world.E);
        await ShouldListAsync("?missing=IrdNumber,Address&pageSize=1&page=3", 2);
        await ShouldListAsync("?missing=Address", 0);

        // R1: the scope of each read.
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        foreach (var token in new[] { world.Fund.Customer, world.Fund.Adviser, world.Admin })
            Number(Items(await FundChargeHttp.GetAsync(token, SummariesPath(world.A.AccountId))).ShouldHaveSingleItem(), "netTax").ShouldBe(492.31m);
        (await SendAsync(null, SummariesPath(world.A.AccountId))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var (token, holder) in new[] { (world.Fund.Customer, world.B), (world.Fund.Adviser, world.B), (south.Admin, world.A), (south.Customer, world.A) })
            (await SendAsync(token, SummariesPath(holder.AccountId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreach (var rest in new[] { "", "/2022", "/2022/unit-holders" })
        {
            var path = YearsPath(world.FundId, rest);
            foreach (var token in new[] { world.Fund.Officer, world.Fund.System })
                (await SendAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
            (await SendAsync(null, path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            (await SendAsync(world.Fund.Adviser, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await SendAsync(world.Fund.Customer, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            (await SendAsync(south.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
            await ShouldRefuseAsync(world.Admin, $"{path}?tenantId={world.Fund.Tenant.PublicId}", "TenantId", "TenantId cannot be set.");
        }
    }

    /// <summary>R9, R30: a quarter that waits is in no figure; an applied one makes the year so far.</summary>
    [Test]
    public async Task AYearInProgress_HasTheQuartersApplied()
    {
        var world = await WorkedOutAsync();
        var waiting = await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId, "/2022"));
        (waiting.GetProperty("through").ValueKind, waiting.GetProperty("final").GetBoolean(), waiting.GetProperty("certificateCount").GetInt32())
            .ShouldBe((JsonValueKind.Null, false, 0));
        FundHttp.Text(waiting, "fundIrdNumber").ShouldBeNull();
        (await FundChargeHttp.GetAsync(world.Admin, SummariesPath(world.A.AccountId))).GetProperty("totalCount").GetInt32().ShouldBe(0);
        (await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId, "/2022/unit-holders"))).GetProperty("totalCount").GetInt32().ShouldBe(0);

        await world.RiseAsync();
        await world.RunAsync(Monday);

        var year = Items(await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId))).ShouldHaveSingleItem();
        (FundHttp.Text(year, "through"), FundHttp.Text(year, "to"), year.GetProperty("final").GetBoolean()).ShouldBe(("2021-12-31", "2022-03-31", false));
        ShouldHave(year, ("certificateCount", 5m), ("totalIncome", 4_500m), ("taxPaid", 120.53m), ("holdersWithoutIrdNumber", 5m));
        var a = Items(await FundChargeHttp.GetAsync(world.Admin, SummariesPath(world.A.AccountId, "?taxYear=2022"))).ShouldHaveSingleItem();
        (FundHttp.Text(a, "through"), a.GetProperty("final").GetBoolean(), Number(a, "netTax")).ShouldBe(("2021-12-31", false, 172.40m));
        (await FundChargeHttp.GetAsync(world.Admin, SummariesPath(world.A.AccountId, "?taxYear=2021"))).GetProperty("totalCount").GetInt32().ShouldBe(0);

        // R12: with no number stored, each lacks it.
        var holder = Items(await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId, $"/2022/unit-holders?accountId={world.A.AccountId}")))
            .ShouldHaveSingleItem().GetProperty("holder");
        (FundHttp.Text(holder, "name"), holder.GetProperty("missing").GetRawText()).ShouldBe(("Jordan Fixture", """["IrdNumber"]"""));

        foreach (var (path, field, message) in new[]
                 {
                     (YearsPath(world.FundId, "/twenty"), "TaxYear", "TaxYear must be a whole number."),
                     (YearsPath(world.FundId, "/twenty/unit-holders"), "TaxYear", "TaxYear must be a whole number."),
                     (YearsPath(world.FundId, "/2022/unit-holders?missing=Phone"), "Missing",
                         "Missing must be one or more of IrdNumber, Address, DateOfBirth, comma-separated."),
                     (YearsPath(world.FundId, "?pageSize=101"), "PageSize", null), (YearsPath(world.FundId, "/2022/unit-holders?page=0"), "Page", null),
                     (SummariesPath(world.A.AccountId, "?taxYear=x"), "TaxYear", "TaxYear must be a whole number."),
                     (SummariesPath(world.A.AccountId, "?pageSize=0"), "PageSize", null)
                 })
        {
            await ShouldRefuseAsync(world.Admin, path, field, message);
        }

        foreach (var path in new[] { YearsPath(world.FundId, "/2021"), YearsPath(world.FundId, "/2021/unit-holders"), YearsPath(Guid.NewGuid()) })
            (await SendAsync(world.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
    }
}
