using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AccountMonitoring;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R44, R45 and R47 (docs/features/fund-units.md): the register of the units of a fund, and its lines.</summary>
[Parallelizable]
public class UnitRegisterReadTests : TestBase
{
    private static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();

    private static string Text(int day) => Day(day).ToString("yyyy-MM-dd");

    private static async Task<JsonElement> ReadAsync(FundUnitWorld world, string rest) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, Path(world, rest), world.Admin), HttpStatusCode.OK);

    private static string Path(FundUnitWorld world, string rest) => $"{FundHttp.Path}/{world.FundId}/unit-register{rest}";

    private static List<(string? Customer, string? Account, decimal Units, string? First, string? Last)> Holders(JsonElement register) =>
        register.GetProperty("items").EnumerateArray()
            .Select(item => (
                FundHttp.Text(item, "customerName"), FundHttp.Text(item, "accountName"), item.GetProperty("units").GetDecimal(),
                FundHttp.Text(item, "firstIssuedOn"), FundHttp.Text(item, "lastChangedOn")))
            .ToList();

    /// <summary>Ned has 600 units on one account, and had 100 on a second one from Tuesday to Wednesday. Olga had 400 from
    /// Tuesday, and 50 of them are cancelled on Thursday.</summary>
    private static async Task<(FundUnitWorld World, Guid Units, Guid Second, Guid Olga)> CreateAsync()
    {
        var world = await FundUnitWorld.CreateAsync();
        var units = await world.OpenHolderAsync("Units");
        var second = await world.OpenHolderAsync("Second");
        var olga = await CustodialHttp.OpenCustodialAsync(world.Admin, world.Fund.People.OtherCustomer.PublicId, "Olga NZD", "NZD");
        await FundUnitDb.IssueAsync(world.FundId, units, Monday, 600m, holding: false);
        await FundUnitDb.IssueAsync(world.FundId, second, Day(1), 100m, holding: false);
        await FundUnitDb.IssueAsync(world.FundId, olga, Day(1), 400m, holding: false);
        await FundUnitDb.CancelAsync(world.FundId, second, Day(2), 100m);
        await FundUnitDb.CancelAsync(world.FundId, olga, Day(3), 50m);
        return (world, units, second, olga);
    }

    [Test]
    public async Task TheRegister_HasEachAccountWithUnits_NowAndAtTheEndOfADay()
    {
        var (world, units, _, _) = await CreateAsync();

        var now = await ReadAsync(world, "");

        Fields(now).ShouldBe(["managedFundId", "date", "unitsOnIssue", "items", "page", "pageSize", "totalCount"]);
        now.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
        now.GetProperty("date").ValueKind.ShouldBe(JsonValueKind.Null);
        (now.GetProperty("unitsOnIssue").GetDecimal(), now.GetProperty("totalCount").GetInt32()).ShouldBe((950m, 2));
        Holders(now).ShouldBe([("Ned North", "Units", 600m, Text(0), Text(0)), ("Olga Other", "Olga NZD", 350m, Text(1), Text(3))]);
        var ned = now.GetProperty("items")[0];
        Fields(ned).ShouldBe(["accountId", "accountName", "customerId", "customerName", "address", "units", "firstIssuedOn", "lastChangedOn"]);
        ned.GetProperty("accountId").GetGuid().ShouldBe(units);
        ned.GetProperty("customerId").GetGuid().ShouldBe(world.Fund.People.Customer.PublicId);

        var tuesday = await ReadAsync(world, $"?date={Text(1)}");
        (FundHttp.Text(tuesday, "date"), tuesday.GetProperty("unitsOnIssue").GetDecimal()).ShouldBe((Text(1), 1_100m));
        Holders(tuesday).ShouldBe([
            ("Ned North", "Second", 100m, Text(1), Text(1)), ("Ned North", "Units", 600m, Text(0), Text(0)), ("Olga Other", "Olga NZD", 400m, Text(1), Text(1))
        ]);
        var before = await ReadAsync(world, $"?date={Text(-1)}");
        (before.GetProperty("unitsOnIssue").GetDecimal(), before.GetProperty("totalCount").GetInt32()).ShouldBe((0m, 0));

        var second = await ReadAsync(world, "?pageSize=1&page=2");
        Holders(second).ShouldHaveSingleItem().Customer.ShouldBe("Olga Other");
        (second.GetProperty("unitsOnIssue").GetDecimal(), second.GetProperty("totalCount").GetInt32()).ShouldBe((950m, 2));
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, Path(world, "?date=today"), world.Admin), "Date", "Date must be a date as yyyy-MM-dd.");
    }

    /// <summary>R44: the address of the due diligence record as it is now, of a person and of a company; none for a
    /// Customer with no record.</summary>
    [Test]
    public async Task TheAddress_IsThatOfTheDueDiligenceRecord()
    {
        var world = await FundUnitWorld.CreateAsync();
        foreach (var customer in new[] { world.Fund.People.Customer, world.Fund.People.OtherCustomer })
        {
            var account = await MonitoringDb.InsertCustodialAccountAsync(customer.PublicId, "NZD");
            await FundUnitDb.IssueAsync(world.FundId, account, Monday, 100m, holding: false);
        }

        (await ReadAsync(world, "")).GetProperty("items").EnumerateArray()
            .ShouldAllBe(item => item.GetProperty("address").ValueKind == JsonValueKind.Null);
        await DueDiligenceHttp.SaveAsync(world.Admin, world.Fund.People.Customer.PublicId);
        await DueDiligenceHttp.SaveAsync(world.Admin, world.Fund.People.OtherCustomer.PublicId, EntityHttp.CompanyBody());

        var items = (await ReadAsync(world, "")).GetProperty("items").EnumerateArray().ToList();

        var address = items[0].GetProperty("address");
        Fields(address).ShouldBe(["lines", "country", "countryName"]);
        address.GetProperty("lines").EnumerateArray().Select(line => line.GetString())
            .ShouldBe([DueDiligenceHttp.AddressLine, "Kelburn", "Wellington 6012"]);
        (FundHttp.Text(address, "country"), FundHttp.Text(address, "countryName")).ShouldBe(("NZ", "New Zealand"));
        var company = (Dictionary<string, object?>)EntityHttp.CompanyEntity()["address"]!;
        items[1].GetProperty("address").GetProperty("lines").EnumerateArray().Select(line => (object?)line.GetString())
            .ShouldBe((IEnumerable<object?>)company["lines"]!);
    }

    [Test]
    public async Task TheLines_HaveTheNewestDayFirst_AndTakeTheirFilters()
    {
        var (world, units, second, olga) = await CreateAsync();

        var list = await ReadAsync(world, "/lines");

        (list.GetProperty("page").GetInt32(), list.GetProperty("pageSize").GetInt32(), list.GetProperty("totalCount").GetInt32()).ShouldBe((1, 20, 5));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Fields(items[0]).ShouldBe(
        [
            "id", "accountId", "accountName", "customerId", "customerName", "date", "kind", "units", "recordedAt", "reason",
            "dealingInstructionId", "transactionId", "pricingErrorId", "fundTaxLineId"
        ]);
        Lines(list).ShouldBe([
            (olga, Text(3), "Cancellation", 50m), (second, Text(2), "Cancellation", 100m), (olga, Text(1), "Issue", 400m),
            (second, Text(1), "Issue", 100m), (units, Text(0), "Issue", 600m)
        ]);
        (FundHttp.Text(items[0], "customerName"), FundHttp.Text(items[0], "accountName")).ShouldBe(("Olga Other", "Olga NZD"));

        Lines(await ReadAsync(world, $"/lines?accountId={second}")).Select(line => line.Kind).ShouldBe(["Cancellation", "Issue"]);
        Lines(await ReadAsync(world, $"/lines?from={Text(1)}&to={Text(2)}")).Count.ShouldBe(3);
        Lines(await ReadAsync(world, "/lines?pageSize=2&page=3")).ShouldBe([(units, Text(0), "Issue", 600m)]);
        Lines(await ReadAsync(world, $"/lines?accountId={Guid.NewGuid()}")).ShouldBeEmpty();
        foreach (var (query, field, message) in new[]
                 {
                     ("?from=x", "From", "From must be a date as yyyy-MM-dd."), ("?to=x", "To", "To must be a date as yyyy-MM-dd."),
                     ($"?from={Text(2)}&to={Text(1)}", "From", "From must not be after To.")
                 })
        {
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, Path(world, "/lines" + query), world.Admin), field, message);
        }
    }

    [Test]
    public async Task AFundWithNoUnit_HasAnEmptyRegister()
    {
        var world = await FundUnitWorld.CreateAsync(unit: false);

        var register = await ReadAsync(world, "");

        (register.GetProperty("unitsOnIssue").GetDecimal(), register.GetProperty("totalCount").GetInt32()).ShouldBe((0m, 0));
        (await ReadAsync(world, "/lines")).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    private static List<(Guid Account, string? Date, string? Kind, decimal Units)> Lines(JsonElement list) =>
        list.GetProperty("items").EnumerateArray()
            .Select(item => (
                item.GetProperty("accountId").GetGuid(), FundHttp.Text(item, "date"), FundHttp.Text(item, "kind"), item.GetProperty("units").GetDecimal()))
            .ToList();
}
