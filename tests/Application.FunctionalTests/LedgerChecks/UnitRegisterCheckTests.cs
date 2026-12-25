using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.LedgerChecks;

/// <summary>Fund units R18 and R19 (docs/features/fund-units.md): the register of the units of every fund against the holdings,
/// in the ledger check.</summary>
[Parallelizable]
public class UnitRegisterCheckTests : TestBase
{
    private static int Compared(JsonElement check) => check.GetProperty("checked").GetProperty("unitRegisters").GetInt32();

    private static List<JsonElement> Differences(JsonElement check) => check.GetProperty("unitRegisters").EnumerateArray().ToList();

    [Test]
    public async Task TheCheck_ListsEachAccountWhoseUnitsAreNotWhatItHolds()
    {
        var world = await FundUnitWorld.CreateAsync();
        var tenantId = world.Fund.Tenant.PublicId;
        var agrees = await world.OpenHolderAsync("Agrees");
        await FundUnitDb.IssueAsync(world.FundId, agrees, Monday, 1_000m);

        var clean = await LedgerCheckHttp.ReadAsync(tenantId);

        (Compared(clean), Differences(clean).Count, clean.GetProperty("agrees").GetBoolean()).ShouldBe((1, 0, true));

        var registered = await world.OpenHolderAsync("Registered only");
        var held = await world.OpenHolderAsync("Held only");
        await FundUnitDb.IssueAsync(world.FundId, registered, Monday, 40m, holding: false);
        await FundUnitDb.HoldAsync(world.FundId, held, Monday, 25m);

        var check = await LedgerCheckHttp.ReadAsync(tenantId);

        check.GetProperty("agrees").GetBoolean().ShouldBeFalse();
        LedgerCheckHttp.HoldingRows(check).ShouldBeEmpty();
        LedgerCheckHttp.AccountRows(check).ShouldBeEmpty();
        var rows = Differences(check);
        rows.Select(row => (
                row.GetProperty("account").GetProperty("id").GetGuid(), row.GetProperty("registerUnits").GetDecimal(),
                row.GetProperty("holdingQuantity").GetDecimal(), row.GetProperty("difference").GetDecimal()))
            .ShouldBe([(held, 0m, 25m, 25m), (registered, 40m, 0m, -40m)]);
        rows[0].EnumerateObject().Select(field => field.Name)
            .ShouldBe(["managedFund", "instrument", "account", "registerUnits", "holdingQuantity", "difference"]);
        var fund = rows[0].GetProperty("managedFund");
        (fund.GetProperty("id").GetGuid(), FundHttp.Text(fund, "name")).ShouldBe((world.FundId, "North Balanced Fund"));
        var instrument = rows[0].GetProperty("instrument");
        (instrument.GetProperty("id").GetGuid(), FundHttp.Text(instrument, "symbol"))
            .ShouldBe(((await FundUnitDb.UnitAsync(world.FundId)).PublicId, "NBF"));

        // With an Account only that one is compared.
        (await DifferencesOfAsync(agrees)).ShouldBe(0);
        (await DifferencesOfAsync(held)).ShouldBe(1);

        async Task<int> DifferencesOfAsync(Guid accountId) => Differences(await LedgerCheckHttp.ReadAsync(tenantId, accountId)).Count;
    }

    [Test]
    public async Task EachTenant_HasItsOwnFundsCompared()
    {
        var north = await FundUnitWorld.CreateAsync();
        await FundUnitDb.IssueAsync(north.FundId, await north.OpenHolderAsync(), Monday, 40m, holding: false);
        var south = await FundWorld.ForAsync("South Co", "south-co");

        var check = await LedgerCheckHttp.ReadAsync(south.Tenant.PublicId);

        (Compared(check), Differences(check).Count, check.GetProperty("agrees").GetBoolean()).ShouldBe((0, 0, true));
        (await LedgerCheckHttp.GetAsync(south.Admin, north.Fund.Tenant.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
