using System.Globalization;
using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-tax-statements R27 to R32 and R46 (docs/features/fund-tax-statements.md): the return figures of a quarter by their
/// route, with the figures of §1.1 six years early.</summary>
[Parallelizable]
public class FundTaxReturnRouteTests : TestBase
{
    private static string ReturnPath(Guid fundId, Guid quarterId, string query = "") => QuartersPath(fundId, $"/{quarterId}/return{query}");

    private static Task<HttpResponseMessage> SendAsync(string? token, string path) => TenantHttp.Send(HttpMethod.Get, path, token);

    private static void ShouldHave(JsonElement item, params (string Field, string Value)[] figures) =>
        figures.Select(row => (row.Field, Figure(item, row.Field))).ShouldBe(figures);

    private static string Figure(JsonElement item, string field) =>
        item.GetProperty(field).GetDecimal().ToString("0.00######", CultureInfo.InvariantCulture);

    private static string Attributed(JsonElement item) => item.GetProperty("attributed").GetRawText();

    [Test]
    public async Task TheReturnOfAQuarter_HasThePositionsOfInlandRevenue()
    {
        var world = await YearAsync();
        await FundTaxDb.SetFundIrdNumberAsync(world.FundId, "49091850");
        var quarters = await world.QuartersAsync();

        var third = await FundChargeHttp.GetAsync(world.Admin, ReturnPath(world.FundId, quarters[0].PublicId));

        Fields(third).ShouldBe(
        [
            "fundTaxQuarterId", "managedFundId", "fundIrdNumber", "taxYear", "quarter", "from", "periodEnd", "currency", "complete", "incompleteDays",
            "totalInvestmentAssetValue", "grossIncome", "deductibleExpenses", "netIncome", "combinedIncome", "taxableIncome", "taxableLoss",
            "incomeNotAttributed", "unattributedAmount", "incomeOfExitedInvestors", "totalIncomeToAttribute", "totalLossToAttribute", "attributed",
            "taxLiability", "exitedInvestorsTaxPayment", "netTaxLiability", "foreignTaxCredit", "imputationCredit", "taxPayable", "returnDueOn"
        ]);
        (third.GetProperty("fundTaxQuarterId").GetGuid(), third.GetProperty("managedFundId").GetGuid(), FundHttp.Text(third, "fundIrdNumber"),
            third.GetProperty("taxYear").GetInt32(), third.GetProperty("quarter").GetInt32(), FundHttp.Text(third, "from"), FundHttp.Text(third, "periodEnd"),
            FundHttp.Text(third, "currency"), FundHttp.Text(third, "returnDueOn"), third.GetProperty("complete").GetBoolean(),
            third.GetProperty("incompleteDays").GetArrayLength())
            .ShouldBe((quarters[0].PublicId, world.FundId, "049091850", 2022, 3, "2021-12-29", "2021-12-31", "NZD", "2022-01-31", true, 0));
        ShouldHave(
            third, ("totalInvestmentAssetValue", "1000000.00"), ("grossIncome", "5410.03"), ("deductibleExpenses", "910.03"), ("netIncome", "4500.00"),
            ("combinedIncome", "4500.00"), ("taxableIncome", "4500.00"), ("incomeOfExitedInvestors", "840.00"), ("totalIncomeToAttribute", "4500.00"),
            ("taxLiability", "120.53"), ("netTaxLiability", "120.53"), ("foreignTaxCredit", "357.65"), ("imputationCredit", "252.00"), ("taxPayable", "120.53"));
        foreach (var field in new[] { "taxableLoss", "incomeNotAttributed", "unattributedAmount", "totalLossToAttribute", "exitedInvestorsTaxPayment" })
            (third.GetProperty(field).GetDecimal(), third.GetProperty(field).GetRawText().StartsWith('-')).ShouldBe((0m, false), field);
        RatesOf(third).ShouldBe([("zero", 1_206.00m, 0m), ("low", 549.00m, 0m), ("mid", 915.00m, 0m), ("top", 1_830.00m, 0m)]);
        Attributed(third).ShouldNotContain("-");

        // R29: the last decimals that no unit has are 0.00 of position 18.
        var fourth = await FundChargeHttp.GetAsync(world.Fund.Officer, ReturnPath(world.FundId, quarters[1].PublicId));
        ShouldHave(
            fourth, ("totalInvestmentAssetValue", "1040102.36"), ("grossIncome", "10513.42"), ("deductibleExpenses", "2513.42"), ("netIncome", "8000.00"),
            ("taxableIncome", "8000.00"), ("unattributedAmount", "-0.00000001"), ("taxLiability", "389.90"), ("netTaxLiability", "389.90"),
            ("foreignTaxCredit", "875.98"), ("imputationCredit", "539.99"), ("taxPayable", "389.90"));
        (fourth.GetProperty("incomeNotAttributed").GetDecimal(), fourth.GetProperty("incomeNotAttributed").GetRawText().StartsWith('-')).ShouldBe((0m, false));
        RatesOf(fourth).ShouldBe([("zero", 800.12m, 0m), ("low", 1_200.58m, 0m), ("mid", 0m, 0m), ("top", 5_999.30m, 0m)]);
        FundHttp.Text(fourth, "returnDueOn").ShouldBe("2022-04-30");

        // R1: the scope.
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        var path = ReturnPath(world.FundId, quarters[0].PublicId);
        (await SendAsync(world.Fund.System, path)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(null, path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SendAsync(world.Fund.Adviser, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(world.Fund.Customer, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(south.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(south.Admin, ReturnPath(south.FundId, quarters[0].PublicId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(world.Admin, ReturnPath(world.FundId, Guid.NewGuid()))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(world.Admin, $"{path}?tenantId={world.Fund.Tenant.PublicId}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>R27, R31: no figures before a quarter is applied; a released one says which day left something out, and so does its
    /// year.</summary>
    [Test]
    public async Task AReleasedQuarter_HasItsFiguresOnceItIsApplied()
    {
        var world = await WorkedOutAsync(complete: false);
        var held = (await world.QuartersAsync()).ShouldHaveSingleItem();
        var path = ReturnPath(world.FundId, held.PublicId);
        (await SendAsync(world.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var item = await QuarterAsync(world.Admin, world.FundId, held.PublicId);
        (await ReleaseAsync(
            world.Admin, world.FundId, held.PublicId, new { reason = "The income of the 30th is final.", rowVersion = FundHttp.Text(item, "rowVersion") }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(world.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await world.RiseAsync();
        await world.RunAsync(Monday);

        var figures = await FundChargeHttp.GetAsync(world.Admin, path);
        figures.GetProperty("complete").GetBoolean().ShouldBeFalse();
        figures.GetProperty("incompleteDays").EnumerateArray().Select(day => day.GetString()).ShouldBe(["2021-12-30"]);
        ShouldHave(figures, ("grossIncome", "4500.00"), ("taxPayable", "120.53"));
        FundHttp.Text(figures, "fundIrdNumber").ShouldBeNull();
        (await FundChargeHttp.GetAsync(world.Admin, YearsPath(world.FundId, "/2022"))).GetProperty("complete").GetBoolean().ShouldBeFalse();
    }

    private static List<(string Rate, decimal Income, decimal Loss)> RatesOf(JsonElement item) => item.GetProperty("attributed").EnumerateObject()
        .Select(rate => (rate.Name, rate.Value.GetProperty("income").GetDecimal(), rate.Value.GetProperty("loss").GetDecimal())).ToList();
}
