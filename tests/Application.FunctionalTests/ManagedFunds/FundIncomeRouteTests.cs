using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundIncomeWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund income R1 and R29 to R31 (docs/features/fund-income.md): the two reads of the income of a fund.</summary>
[Parallelizable]
public class FundIncomeRouteTests : TestBase
{
    private static string Path(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/income{rest}";

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd");

    private static Task<HttpResponseMessage> GetAsync(string? token, string path) => TenantHttp.Send(HttpMethod.Get, path, token);

    private static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();

    private static decimal Number(JsonElement item, string field) => item.GetProperty(field).GetDecimal();

    [Test]
    public async Task TheSeries_IsEmptyBeforeTheFirstDay_ThenNewestFirst_WithItsFilters()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await world.AddTheWeekAsync();
        var other = await AddInstrumentAsync(world.Fund, "OTHER.SIM", "USD", FifTreatment.ExemptOther);
        await world.HoldAsync(world.Usd, other, 1m, Monday);
        (await FundChargeHttp.GetAsync(world.Admin, Path(world.FundId))).GetProperty("totalCount").GetInt32().ShouldBe(0);

        await world.RunAsync(Wednesday);

        var list = await FundChargeHttp.GetAsync(world.Admin, Path(world.FundId));
        (list.GetProperty("page").GetInt32(), list.GetProperty("pageSize").GetInt32(), list.GetProperty("totalCount").GetInt32()).ShouldBe((1, 20, 6));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Fields(items[0]).ShouldBe(
        [
            "date", "taxYear", "assessableIncome", "deductions", "taxableAmount", "notIncomeAmount", "imputationCredits", "foreignTaxCredits",
            "complete", "incompleteLines"
        ]);
        var friday = items[^1];
        (FundHttp.Text(friday, "date"), friday.GetProperty("taxYear").GetInt32(), friday.GetProperty("complete").GetBoolean(),
            friday.GetProperty("incompleteLines").GetInt32()).ShouldBe(("2021-03-05", 2021, true, 0));
        (Number(friday, "assessableIncome"), Number(friday, "deductions"), Number(friday, "taxableAmount"), Number(friday, "imputationCredits"))
            .ShouldBe((4_215.75547945m, 50.09786301m, 4_165.65761644m, 1_050m));
        (Number(items[2], "notIncomeAmount"), Number(items[0], "foreignTaxCredits")).ShouldBe((83_883.20m, 354.24m));

        async Task ShouldListAsync(string query, int totalCount, params DateOnly[] days)
        {
            var page = await FundChargeHttp.GetAsync(world.Admin, Path(world.FundId, query));
            page.GetProperty("items").EnumerateArray().Select(item => FundHttp.Text(item, "date")).ShouldBe(days.Select(Text), query);
            page.GetProperty("totalCount").GetInt32().ShouldBe(totalCount, query);
        }

        await ShouldListAsync($"?from={Text(Saturday)}&to={Text(Monday)}", 3, Monday, Sunday, Saturday);
        await ShouldListAsync($"?from={Text(Tuesday)}", 2, Wednesday, Tuesday);
        await ShouldListAsync($"?to={Text(Friday)}", 1, Friday);
        await ShouldListAsync("?complete=false", 2, Wednesday, Tuesday);
        await ShouldListAsync("?complete=true&pageSize=1", 4, Monday);
        await ShouldListAsync("?taxYear=2021&page=2&pageSize=4", 6, Saturday, Friday);
        await ShouldListAsync("?taxYear=2022", 0);
    }

    [TestCase("?from=2021-02-30", "From", "From must be a date as yyyy-MM-dd.")]
    [TestCase("?to=01/03/2021", "To", "To must be a date as yyyy-MM-dd.")]
    [TestCase("?from=2021-03-02&to=2021-03-01", "From", "From must not be after To.")]
    [TestCase("?taxYear=2021.5", "TaxYear", "TaxYear must be a whole number.")]
    [TestCase("?taxYear=", "TaxYear", "TaxYear must be a whole number.")]
    [TestCase("?complete=yes", "Complete", "Complete must be true or false.")]
    [TestCase("/2021-02-30", "Date", "Date must be a date as yyyy-MM-dd.")]
    [TestCase("/yesterday", "Date", "Date must be a date as yyyy-MM-dd.")]
    public async Task AValueThatIsNotOne_Returns400AtItsField(string rest, string field, string message)
    {
        var world = await FundWorld.CreateAsync("NZD");

        await FundHttp.ShouldRefuseAsync(await GetAsync(world.Admin, Path(world.FundId, rest)), field, message);
    }

    [TestCase("?page=0", "Page")]
    [TestCase("?pageSize=101", "PageSize")]
    public async Task APageOutOfBounds_Returns400(string rest, string field)
    {
        var world = await FundWorld.CreateAsync("NZD");

        var problem = await FundHttp.JsonAsync(await GetAsync(world.Admin, Path(world.FundId, rest)), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue(problem.ToString());
    }

    [Test]
    public async Task ADay_HasItsLinesInOrder_EachWithTheFieldsOfItsKind()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var (interest, sale) = await world.AddTheWeekAsync();
        // The names and the times are not in the order in which the rows are stored.
        var audit = await FundChargeDb.AddExpenseAsync(world.FundId, Friday, amount: 365m, days: 365, name: "Audit");
        var late = await FundIncomeDb.AddInterestAsync(world.Nzd, 1m, FundValuationDb.At(Monday, 16));
        var early = await FundIncomeDb.AddInterestAsync(world.Nzd, 2m, FundValuationDb.At(Monday, 9));

        var run = await world.RunAsync(Wednesday);

        var friday = await FundChargeHttp.GetAsync(world.Admin, Path(world.FundId, $"/{Text(Friday)}"));
        Fields(friday).ShouldBe(
        [
            "managedFundId", "date", "taxYear", "daysInTaxYear", "currency", "assessableIncome", "deductions", "netAmount", "taxableAmount",
            "notIncomeAmount", "imputationCredits", "foreignTaxCredits", "complete", "incompleteLines", "lines", "runId", "workedOutAt"
        ]);
        (friday.GetProperty("managedFundId").GetGuid(), FundHttp.Text(friday, "date"), friday.GetProperty("daysInTaxYear").GetInt32(),
            FundHttp.Text(friday, "currency"), friday.GetProperty("runId").GetGuid()).ShouldBe((world.FundId, "2021-03-05", 365, "NZD", run.PublicId));
        (Number(friday, "netAmount"), Number(friday, "deductions")).ShouldBe((4_164.65761644m, 51.09786301m));

        var lines = friday.GetProperty("lines").EnumerateArray().ToList();
        lines.Select(line => (FundHttp.Text(line, "kind"), FundHttp.Text(line, "symbol") ?? FundHttp.Text(line, "fundExpenseName"))).ShouldBe(
        [
            ("Holding", "ACME.SIM"), ("Holding", "GLOBEX.SIM"), ("Dividend", "KORU"), ("Interest", null), ("ManagementFee", null),
            ("Expense", "Audit"), ("Expense", "Supervisor fee, year to February 2028")
        ]);
        string[] first = ["kind", "status", "reason", "accountId", "accountName"];
        Fields(lines[0]).ShouldBe(
        [
            .. first, "instrumentId", "symbol", "name", "treatment", "quantity", "valuationDate", "currency", "sourceAmount", "fx", "openingValue",
            "fairDividendRate", "amount"
        ]);
        (lines[0].GetProperty("accountId").GetGuid(), lines[0].GetProperty("instrumentId").GetGuid(), FundHttp.Text(lines[0], "treatment"),
            FundHttp.Text(lines[0], "valuationDate")).ShouldBe((world.Usd, world.Acme, "Attributing", "2021-03-04"));
        new[] { "quantity", "sourceAmount", "openingValue", "fairDividendRate", "amount" }.Select(field => Number(lines[0], field))
            .ShouldBe([2_000m, 150_000m, 247_500m, 0.05m, 33.90410959m]);
        var fx = lines[0].GetProperty("fx");
        (Number(fx, "rate"), FundHttp.Text(fx, "date"), FundHttp.Text(fx, "source")).ShouldBe((1.65m, "2021-03-04", "Frankfurter"));
        Fields(lines[2]).ShouldBe(
        [
            .. first, "instrumentId", "symbol", "name", "treatment", "corporateActionId", "exDay", "currency", "sourceAmount", "fx", "grossAmount",
            "imputationCredit", "foreignTax", "amount"
        ]);
        new[] { "sourceAmount", "grossAmount", "imputationCredit", "foreignTax", "amount" }.Select(field => Number(lines[2], field))
            .ShouldBe([4_050m, 3_000m, 1_050m, 0m, 4_050m]);
        (FundHttp.Text(lines[2], "exDay"), lines[2].GetProperty("fx").ValueKind, lines[2].GetProperty("reason").ValueKind)
            .ShouldBe(("2021-03-05", JsonValueKind.Null, JsonValueKind.Null));
        Fields(lines[3]).ShouldBe([.. first, "transactionId", "bookedAt", "currency", "sourceAmount", "fx", "amount"]);
        (lines[3].GetProperty("transactionId").GetGuid(), lines[3].GetProperty("bookedAt").GetDateTimeOffset())
            .ShouldBe((interest, FundValuationDb.At(Friday).AddMinutes(10)));
        Fields(lines[4]).ShouldBe([.. first, "currency", "sourceAmount", "fx", "amount"]);
        (lines[4].GetProperty("accountId").ValueKind, lines[4].GetProperty("accountName").ValueKind).ShouldBe((JsonValueKind.Null, JsonValueKind.Null));
        Fields(lines[5]).ShouldBe([.. first, "fundExpenseId", "fundExpenseName", "currency", "sourceAmount", "fx", "amount"]);
        lines[5].GetProperty("fundExpenseId").GetGuid().ShouldBe(audit);

        // The interest and the sale of Monday are by the time they were booked.
        var monday = (await FundChargeHttp.GetAsync(world.Admin, Path(world.FundId, $"/{Text(Monday)}"))).GetProperty("lines").EnumerateArray()
            .Where(line => line.TryGetProperty("transactionId", out _)).ToList();
        monday.Select(line => line.GetProperty("transactionId").GetGuid()).ShouldBe([early, sale, late]);
        Fields(monday[1]).ShouldBe(
            [.. first, "instrumentId", "symbol", "name", "treatment", "transactionId", "bookedAt", "currency", "sourceAmount", "fx", "amount"]);
        (FundHttp.Text(monday[1], "status"), FundHttp.Text(monday[1], "reason"), FundHttp.Text(monday[1], "symbol"))
            .ShouldBe(("NotIncome", "FairDividendRateMethod", "GLOBEX.SIM"));
    }

    /// <summary>R20, R30: the amount of a line that is not worked out is <c>null</c>, and so is the figure of a holding that was not
    /// valued.</summary>
    [Test]
    public async Task ALineThatIsNotWorkedOut_HasNoAmount()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var silent = await AddInstrumentAsync(world.Fund, "SILENT.SIM", "USD", FifTreatment.Attributing);
        await world.HoldAsync(world.Usd, silent, 7m);
        await world.RunAsync(Friday);

        var day = await FundChargeHttp.GetAsync(world.Fund.Officer, Path(world.FundId, $"/{Text(Friday)}"));

        (day.GetProperty("complete").GetBoolean(), day.GetProperty("incompleteLines").GetInt32()).ShouldBe((false, 1));
        var line = day.GetProperty("lines").EnumerateArray().Last();
        (FundHttp.Text(line, "symbol"), FundHttp.Text(line, "status"), FundHttp.Text(line, "reason")).ShouldBe(("SILENT.SIM", "NotWorkedOut", "NotValued"));
        new[] { "sourceAmount", "fx", "amount" }.Select(field => line.GetProperty(field).ValueKind).ShouldAllBe(kind => kind == JsonValueKind.Null);
        line.TryGetProperty("openingValue", out _).ShouldBeFalse();
    }

    [Test]
    public async Task ADayThatIsNotStored_Returns404()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await world.RunAsync(Saturday);

        foreach (var day in new[] { Thursday, Sunday, Sunday.AddYears(9) })
        {
            (await GetAsync(world.Admin, Path(world.FundId, $"/{Text(day)}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound, Text(day));
        }
    }

    /// <summary>R1: who reads. Nobody but a SystemAdmin names a Tenant.</summary>
    [Test]
    public async Task EachRole_OnBothRoutes()
    {
        var world = await FundIncomeWorld.CreateAsync();
        await world.RunAsync(Friday);

        foreach (var path in new[] { Path(world.FundId), Path(world.FundId, $"/{Text(Friday)}") })
        {
            foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
            {
                (await GetAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
            }

            foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer })
            {
                (await GetAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            }

            var anonymous = await GetAsync(null, path);
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            anonymous.Headers.Location.ShouldBeNull();
            foreach (var token in new[] { world.Admin, world.Fund.Officer })
            {
                await FundHttp.ShouldRefuseAsync(
                    await GetAsync(token, $"{path}?tenantId={world.Fund.Tenant.PublicId}"), "TenantId", "TenantId cannot be set.");
            }
        }

        await ValuationRunHttp.DisableTenantAsync(world.Fund.Tenant.Id);
        (await GetAsync(world.Admin, Path(world.FundId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AFundOfAnotherTenant_AndAnUnknownOne_Return404_OnBothRoutes()
    {
        var world = await FundIncomeWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        await world.RunAsync(Friday);

        foreach (var rest in new[] { "", $"/{Text(Friday)}" })
        {
            (await GetAsync(other.Admin, Path(world.FundId, rest))).StatusCode.ShouldBe(HttpStatusCode.NotFound, rest);
            (await GetAsync(world.Admin, Path(Guid.NewGuid(), rest))).StatusCode.ShouldBe(HttpStatusCode.NotFound, rest);
        }
    }
}
