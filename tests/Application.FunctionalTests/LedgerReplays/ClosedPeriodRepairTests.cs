using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.Transactions;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;

namespace MyWealthV2.Application.FunctionalTests.LedgerReplays;

/// <summary>Period-close R26, R27 (example 5): derived cost is not guarded by a close, and a fault in the closed period
/// stays until the date moves back. The rows are written as before the entry check, straight in the database.</summary>
[Parallelizable]
public class ClosedPeriodRepairTests : TestBase
{
    [Test]
    public async Task Example5_VVV_ALedgerRepairRestatesJ2_InTheClosedPeriod_WithARecord()
    {
        var world = await Example5Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
        var facts = await BackdatedHttp.FactsAsync(world.J1, world.J2, world.J3);

        var result = await RepairAsync(world.TenantPublicId, world.AccountId, world.Vvv);

        Rebuilt(result).ShouldHaveSingleItem().GetProperty("restatedLegs").GetInt32().ShouldBe(1);
        (await LegCostAsync(world.J2)).ShouldBe(-520m);
        (await LegRowsAsync(world.J2)).ShouldBe([(-400m, -520m)]);
        (await HoldingAsync(world.AccountId, world.Vvv)).ShouldBe((160m, 2080m));
        (await RecordCountAsync(world.TenantId)).ShouldBe(1);
        (await BackdatedHttp.FactsAsync(world.J1, world.J2, world.J3)).ShouldBe(facts);
        (await PeriodCloseHttp.ClosedThroughAsync(world.Token, "north-advisory")).ShouldBe("2026-03-31");

        Rebuilt(await RepairAsync(world.TenantPublicId, world.AccountId, world.Vvv)).ShouldBeEmpty();
        (await RecordCountAsync(world.TenantId)).ShouldBe(1);
    }

    [Test]
    public async Task Example5_WWW_AFaultInTheClosedPeriod_StaysUntilTheDateMovesBack()
    {
        var world = await Example5Async();
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");

        var earlier = LedgerChecks.LedgerCheckHttp.Security(world.AccountId, "StockIn", world.Www, 20m, "2026-02-27T01:00:00Z", cost: 200m);
        (await PeriodCloseHttp.RefusalAsync(await CustodialHttp.PostAsync(world.Token, earlier), "BookedAt")).ShouldBe([
            "The period is closed through 2026-03-31 (UTC). bookedAt must be 2026-04-01T00:00:00Z or later."
        ]);
        (await BackdatedHttp.RefusalAsync(await CustodialHttp.ReverseAsync(world.Token, world.N2))).ShouldBe([
            "This transaction was booked in a period that is closed through 2026-03-31 (UTC) and cannot be reversed. Enter the correction as a new transaction."
        ]);
        var open = await CustodialHttp.PostAsync(
            world.Token, LedgerChecks.LedgerCheckHttp.Security(world.AccountId, "StockIn", world.Www, 20m, "2026-04-10T01:00:00Z", cost: 200m));
        (await BackdatedHttp.RefusalAsync(open)).ShouldNotBeEmpty();
        NotRebuilt(await RepairAsync(world.TenantPublicId, world.AccountId, world.Www)).ShouldHaveSingleItem();

        await PeriodCloseHttp.ReopenAsync(world.Token, "2026-01-31", "Repair WWW");
        await BackdatedHttp.CreatedAsync(await CustodialHttp.PostAsync(world.Token, earlier));

        (await HoldingAsync(world.AccountId, world.Www)).ShouldBe((50m, 500m));
        await PeriodCloseHttp.CloseAsync(world.Token, "2026-03-31");
    }

    /// <summary>Period-close example 5: E2 in USD with <c>VVV</c> J1, J2, J3 and <c>WWW</c> N1, N2, each second row written
    /// before the entry check.</summary>
    private static async Task<Example5World> Example5Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e2 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E2", "Brokerage", "USD");
        var vvv = await CustodialHttp.CreateInstrumentAsync(token, "VVV", "USD", price: null);
        var www = await CustodialHttp.CreateInstrumentAsync(token, "WWW", "USD", price: null);
        await InsertCashAsync(e2, "TransferIn", 5000m, "2026-02-01T01:00:00Z");
        var j1 = await InsertSecurityAsync(e2, "Buy", vvv, 100m, "2026-02-02T01:00:00Z", price: 10.00m);
        var j2 = await InsertSecurityAsync(e2, "Sell", vvv, 40m, "2026-02-10T01:00:00Z", price: 15.00m);
        var j3 = await InsertSecurityAsync(e2, "Buy", vvv, 100m, "2026-02-05T01:00:00Z", price: 16.00m);
        await InsertSecurityAsync(e2, "StockIn", www, 50m, "2026-03-10T01:00:00Z", cost: 500m);
        var n2 = await InsertSecurityAsync(e2, "StockOut", www, 20m, "2026-03-01T01:00:00Z");
        (await LegCostAsync(j2)).ShouldBe(-400m);
        (await LegCostAsync(n2)).ShouldBe(-200m);
        return new Example5World(tenant.Id, tenant.PublicId, token, e2, vvv, www, j1, j2, j3, n2);
    }

    private sealed record Example5World(
        int TenantId,
        Guid TenantPublicId,
        string Token,
        Guid AccountId,
        Guid Vvv,
        Guid Www,
        Guid J1,
        Guid J2,
        Guid J3,
        Guid N2);
}
