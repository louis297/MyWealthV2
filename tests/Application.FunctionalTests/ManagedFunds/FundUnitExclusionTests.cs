using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.MarketData;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R6, R7 and R49 (docs/features/fund-units.md): only the platform prices a unit, no feed reaches it, and
/// no custodian holds it.</summary>
[Parallelizable]
public class FundUnitExclusionTests : TestBase
{
    [Test]
    public async Task APriceRun_LeavesTheUnitOut_WhateverItsSymbolEndsWith()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var share = await MarketDataHttp.AddInstrumentAsync(tenant.Id, "ACME.SIM", "USD");
        var unit = await FundUnitDb.InsertAsync(tenant.Id, "NBF.SIM");
        MarketDataHttp.Prices.Answer(MarketDataHttp.Item("ACME.SIM", "USD", 101.37m), MarketDataHttp.Item("NBF.SIM", "USD", 9.99m));

        var outcome = await MarketDataHttp.RunAsync();

        (outcome.Failed, outcome.Stored).ShouldBe((false, 1));
        (await MarketDataHttp.PricesOfAsync(share.Id)).ShouldHaveSingleItem().Price.ShouldBe(101.37m);
        (await MarketDataHttp.PricesOfAsync(unit.Id)).ShouldBeEmpty();
    }

    /// <summary>The one query every price job lists its Instruments with, the vendor's daily one included.</summary>
    [Test]
    public async Task TheInstrumentsAPriceJobServes_HaveNoUnit()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var share = await MarketDataHttp.AddInstrumentAsync(tenant.Id, "VTI", "USD");
        await FundUnitDb.InsertAsync(tenant.Id);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var active = await scope.ServiceProvider.GetRequiredService<IActiveInstrumentCatalog>().ListActiveAsync();

        active.Select(row => row.Id).ShouldBe([share.Id]);
    }

    [Test]
    public async Task AnAnnouncement_OfTheSymbolOfAUnit_IsProcessedAsForNoInstrument()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        await FundUnitDb.InsertAsync(tenant.Id, "NBF.SIM");

        await CorporateActionFeedHttp.DeliverAsync(CorporateActionFeedHttp.Item(symbol: "NBF.SIM"));

        (await CorporateActionFeedHttp.ActionsOfAsync(tenant.Id)).ShouldBeEmpty();
        (await CorporateActionFeedHttp.AnnouncementsAsync()).ShouldHaveSingleItem().SkipReason.ShouldBe(AnnouncementSkipReason.NoInstrument);
    }

    [Test]
    public async Task ACustodyMovement_OfTheSymbolOfAUnit_HasNoInstrument()
    {
        var world = await TransferWorld.CreateAsync();
        await FundUnitDb.InsertAsync(world.Tenant.Id);
        TransferHttp.Feed.AddMovement(world.Safekeeping.AccountNumber, CustodyMovementDirection.In, "NBF", 100m);

        await TransferHttp.PullAsync();

        (await TransferHttp.MovementsAsync(world.Safekeeping.Id)).ShouldHaveSingleItem().InstrumentId.ShouldBeNull();
    }

    /// <summary>R49: the unit register is the record of the units, not a custodian.</summary>
    [Test]
    public async Task AUnitHolding_IsInNoLineOfACustodianReconciliation()
    {
        var world = await TransferWorld.CreateAsync();
        var unit = await FundUnitDb.InsertAsync(world.Tenant.Id);
        await OrderHttp.InsertHoldingAsync(world.AccountId, unit.PublicId, 1_000m, 1m);
        await TransferHttp.PullAndProcessAsync();

        var created = await TransferHttp.Send(
            HttpMethod.Post, "/custodian-reconciliations", world.TenantAdmin, new { safekeepingAccountId = world.Safekeeping.PublicId });
        var run = await FundHttp.JsonAsync(
            await TransferHttp.Send(HttpMethod.Get, $"/custodian-reconciliations/{await CustodialHttp.ReadIdAsync(created)}", world.TenantAdmin),
            System.Net.HttpStatusCode.OK);

        run.GetProperty("lines").EnumerateArray().Select(line => line.GetProperty("instrument").GetProperty("id").GetGuid())
            .ShouldBe([world.InstrumentId]);
    }
}
