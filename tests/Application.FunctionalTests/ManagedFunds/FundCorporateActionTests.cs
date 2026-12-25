using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionFeedHttp;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionHttp;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionRuns;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed-funds R27: a split and a bonus issue reach every Custodial account of the Tenant that holds the
/// Instrument, of every custody pool.</summary>
[Parallelizable]
public class FundCorporateActionTests : TestBase
{
    /// <summary>Ned with 100 shares of <c>ACME.SIM</c>, Olga with 10, and the fund with 1,000 and some cash.</summary>
    private sealed record World(
        FundWorld Funds, Holders Holders, Guid FundAccount, SafekeepingAccount Safekeeping, SafekeepingAccount FundSafekeeping)
    {
        public string Admin => Funds.Admin;

        public async Task<Guid> ActionIdAsync() => (await ActionsOfAsync(Funds.Tenant.Id)).Single().PublicId;
    }

    private static async Task<World> CreateAsync()
    {
        var funds = await FundWorld.CreateAsync("USD");
        var holders = await HoldersAsync(funds.People, "ACME.SIM");
        var world = new World(
            funds, holders, await funds.OpenAsync(), await SafekeepingHttp.EnsureActiveAsync(funds.Tenant.Id, "USD"),
            await FundOutsideHttp.SafekeepingAccountAsync(funds.Fund));
        await FundAccountHttp.AddCashAsync(world.FundAccount, 50_000m);
        await OrderHttp.InsertHoldingAsync(world.FundAccount, holders.InstrumentId, 1_000m);
        return world;
    }

    private static async Task<List<JsonElement>> EntitlementItemsAsync(string token, Guid actionId) =>
        (await GetAsync(token, $"{Root}/{actionId}/entitlements")).GetProperty("items").EnumerateArray().ToList();

    [TestCase(CorporateActionKind.Split, 2, 1, 2_000)]
    [TestCase(CorporateActionKind.Bonus, 1, 10, 1_100)]
    public async Task AShareChange_IsPostedOnTheFundAccount_AsOnAnAccountOfACustomer(
        CorporateActionKind kind, int ratioNew, int ratioHeld, decimal after)
    {
        var world = await CreateAsync();
        await AddPriceAsync(world.Holders.InstrumentId, Today, 25m);
        var order = await OrderHttp.PlaceAsync(world.Admin, world.FundAccount, world.Holders.InstrumentId, "Buy", 1m);
        await DeliverAsync(Item(kind: kind, ratioNew: ratioNew, ratioHeld: ratioHeld));
        await DeliverAsync(Item(version: 2, status: PartyActionStatus.Effective, kind: kind, ratioNew: ratioNew, ratioHeld: ratioHeld));
        var action = await world.ActionIdAsync();

        // The open order of the fund account gets the cancel of the platform, as any order in the Instrument.
        (await OrderHttp.OrderAsync(order)).Status.ShouldBe(OrderStatus.Cancelled);
        (await RunApplyAsync()).Posted.ShouldBe(3);

        var items = await EntitlementItemsAsync(world.Admin, action);
        items.Select(item => (item.GetProperty("accountId").GetGuid(), FundHttp.Text(item, "customerName"), FundHttp.Text(item, "managedFundName")))
            .ShouldBe([(world.Holders.Ned, "Ned North", null), (world.Holders.Olga, items[1].GetProperty("customerName").GetString(), null),
                (world.FundAccount, null, "North Balanced Fund")]);
        FundHttp.Text(items[2], "customerId").ShouldBeNull();
        FundHttp.Text(items[2], "managedFundId").ShouldBe(world.Funds.FundId.ToString());
        (FundHttp.Text(items[2], "status"), items[2].GetProperty("quantityBefore").GetDecimal(), items[2].GetProperty("quantityAfter").GetDecimal())
            .ShouldBe(("Posted", 1_000m, after));
        (await ItemAsync(world.Admin, action)).GetProperty("entitlements").GetProperty("total").GetInt32().ShouldBe(3);

        // An Adviser sees the entitlements of assigned Customers only.
        (await EntitlementItemsAsync(world.Funds.Adviser, action)).Select(item => item.GetProperty("accountId").GetGuid())
            .ShouldBe([world.Holders.Ned]);

        // Each custodian account reports its own movement; both are matched to the one corporate action.
        foreach (var (account, quantity) in new[] { (world.Safekeeping, 110m), (world.FundSafekeeping, after - 1_000m) })
        {
            TransferHttp.Feed.AddMovement(account.AccountNumber, CustodyMovementDirection.In, "ACME.SIM", quantity,
                kind: CustodyMovementKind.CorporateAction, corporateActionId: "w-CA1");
        }

        await TransferHttp.PullAndProcessAsync();
        foreach (var account in new[] { world.Safekeeping, world.FundSafekeeping })
        {
            (await TransferHttp.MovementsAsync(account.Id)).ShouldHaveSingleItem().Status.ShouldBe(CustodyMovementStatus.Matched);
        }
    }
}
