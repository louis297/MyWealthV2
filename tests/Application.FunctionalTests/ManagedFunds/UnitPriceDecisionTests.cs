using System.Net;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R28 to R32 (docs/features/fund-units.md): the three ways out of a held price.</summary>
[Parallelizable]
public class UnitPriceDecisionTests : TestBase
{
    private const string Contract = "NEWCO.SIM: 100 shares at 35.00 USD, the price of the broker's contract note of 11 February";

    private static readonly object Statement = new { netAssetValue = 1_012_560.34m, reason = $"  {Contract} " };

    /// <summary>A fund whose Tuesday is held because its valuation is incomplete, with a holder of its 1,000,000
    /// units.</summary>
    private static async Task<(FundUnitWorld World, Guid Holder)> IncompleteAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await FundUnitWorld.CreateAsync(name: name, code: code);
        var holder = await world.LaunchAsync();
        await world.AddDollarsAsync(1, 3_500m);
        await world.RunAsync(1);
        (await PriceAsync(world, 1)).HoldReasons.ShouldBe(UnitPriceHoldReasons.IncompleteValuation);
        return (world, holder);
    }

    /// <summary>A fund whose Tuesday is held because its price moved 6%.</summary>
    private static async Task<(FundUnitWorld World, Guid Holder)> MovedAsync()
    {
        var world = await FundUnitWorld.CreateAsync();
        var holder = await world.LaunchAsync();
        await world.ChangeAsync(1, 60_000m);
        await world.RunAsync(1);
        (await PriceAsync(world, 1)).HoldReasons.ShouldBe(UnitPriceHoldReasons.PriceMove);
        return (world, holder);
    }

    private static async Task<UnitPrice> PriceAsync(FundUnitWorld world, int day) =>
        (await FundUnitDb.PricesAsync(world.FundId)).Single(row => row.Date == Day(day));

    private static async Task SettleAsync(FundUnitWorld world, string token, string action, object? with = null)
    {
        var response = await DecideAsync(token, world.FundId, Day(1), action, with);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    /// <summary>§1.1: the first held day of the example, and the run after it.</summary>
    [Test]
    public async Task AStatedValue_IsPublishedOnceASecondPersonApprovedIt_AndTheNextRunCatchesUp()
    {
        var (world, holder) = await IncompleteAsync();
        await FundHttp.ShouldRefuseAsync(
            await DecideAsync(world.Admin, world.FundId, Day(1), "release", new { reason = "Looks right" }),
            "", "The net asset value of this day is incomplete. State a value or pass the day over.");

        await SettleAsync(world, world.Admin, "stated-value", Statement);

        var stated = await PriceAsync(world, 1);
        (stated.Status, stated.Basis, stated.StatedNetAssetValue, stated.StatedPrice, stated.StatedMovePercent, stated.StatedReason)
            .ShouldBe((UnitPriceStatus.Held, UnitPriceBasis.NetAssetValue, 1_012_560.34m, 1.0126m, 1.26m, Contract));
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Monday);
        await FundHttp.ShouldRefuseAsync(
            await DecideAsync(world.Admin, world.FundId, Day(1), "stated-value/approve"), "", "A stated value is approved by a second person.");

        await SettleAsync(world, world.SecondAdmin, "stated-value/approve");

        var price = await PriceAsync(world, 1);
        (price.Status, price.Basis, price.Price, price.WorkedOutPrice, price.DecisionKind, price.DecisionReason)
            .ShouldBe((UnitPriceStatus.Published, UnitPriceBasis.StatedValue, 1.0126m, 1.0000m, UnitPriceDecisionKind.StatedValueApproved, Contract));
        price.StatedByUserId.ShouldNotBe(price.DecidedByUserId);
        var row = (await FundUnitDb.PriceRowsAsync(world.FundId))[^1];
        (row.AsOfDate, row.Price, row.Source, row.FetchedAt).ShouldBe((Day(1), 1.0126m, "UnitPrice", price.PublishedAt!.Value));
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Day(1));

        // R32: the decision starts no run; the next one takes the fund and the holder up from there.
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Day(1));
        (await ValuationRunDb.StoredAsync(holder)).ShouldBeEmpty();
        await ValuationHttp.AddRateAsync("USD", "NZD", Day(2), 1.6612m);
        await world.RunAsync(2);

        (await PriceAsync(world, 2)).Price.ShouldBe(1.0058m);
        (await ValuationRunDb.StoredAsync(holder)).Select(stored => (stored.Date, stored.Total)).ShouldBe([(Day(1), 1_012_600m), (Day(2), 1_005_800m)]);
    }

    [Test]
    public async Task ARelease_PublishesThePriceThatWasWorkedOut_AndDropsAStatedValue()
    {
        var (world, _) = await MovedAsync();
        await SettleAsync(world, world.Admin, "stated-value", Statement);

        await SettleAsync(world, world.Admin, "release", new { reason = " ACME.SIM closed 17% up on the takeover offer " });

        var price = await PriceAsync(world, 1);
        (price.Status, price.Basis, price.Price, price.DecisionKind, price.DecisionReason, price.StatedPrice).ShouldBe(
            (UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1.0600m, UnitPriceDecisionKind.Released, "ACME.SIM closed 17% up on the takeover offer", null));
        price.HoldReasons.ShouldBe(UnitPriceHoldReasons.PriceMove);
        (await FundUnitDb.PriceRowsAsync(world.FundId)).Select(row => (row.AsOfDate, row.Price)).ShouldBe([(Monday, 1m), (Day(1), 1.06m)]);
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Day(1));
    }

    [Test]
    public async Task ADayPassedOver_NeverHasAPrice_AndTheFundGoesOn()
    {
        var (world, holder) = await IncompleteAsync();

        await SettleAsync(world, world.Admin, "pass", new { reason = "NEWCO.SIM has no price before Wednesday" });

        var price = await PriceAsync(world, 1);
        (price.Status, price.Price, price.PublishedAt, price.DecisionKind).ShouldBe((UnitPriceStatus.NotPriced, null, null, UnitPriceDecisionKind.PassedOver));
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Day(1));
        await ValuationHttp.AddRateAsync("USD", "NZD", Day(2), 1.6612m);
        await world.RunAsync(2);

        // R22, R27: the day after is compared with the last published price, and the day itself has no price row.
        var next = await PriceAsync(world, 2);
        (next.Status, next.PreviousPriceDate, next.Price).ShouldBe((UnitPriceStatus.Published, Monday, 1.0058m));
        (await FundUnitDb.PriceRowsAsync(world.FundId)).Select(row => row.AsOfDate).ShouldBe([Monday, Day(2)]);
        (await ValuationRunDb.StoredAsync(holder)).Select(stored => (stored.Date, stored.Total)).ShouldBe([(Day(1), 1_000_000m), (Day(2), 1_005_800m)]);
    }

    [Test]
    public async Task AStatedValue_IsReplacedByALaterOne_AndTakenOffByAWithdrawal()
    {
        var (world, _) = await IncompleteAsync();
        await SettleAsync(world, world.Admin, "stated-value", Statement);
        await SettleAsync(world, world.SecondAdmin, "stated-value", new { netAssetValue = 1_012_000m, reason = "Checked again" });
        var second = await PriceAsync(world, 1);
        (second.StatedNetAssetValue, second.StatedPrice, second.StatedReason).ShouldBe((1_012_000m, 1.0120m, "Checked again"));

        await SettleAsync(world, world.Admin, "stated-value/withdraw");

        var price = await PriceAsync(world, 1);
        (price.Status, price.StatedNetAssetValue, price.StatedPrice, price.StatedReason, price.StatedByUserId, price.StatedAt)
            .ShouldBe((UnitPriceStatus.Held, null, null, null, null, null));
        foreach (var action in new[] { "approve", "withdraw" })
        {
            await FundHttp.ShouldRefuseAsync(
                await DecideAsync(world.Admin, world.FundId, Day(1), $"stated-value/{action}"), "", "No stated value waits for approval.");
        }
    }

    /// <summary>R28, R30: the shape of a body, then the state of the record.</summary>
    [Test]
    public async Task ARefusal_NamesItsField_AndWritesNothing()
    {
        var (world, _) = await IncompleteAsync();
        var before = Convert.ToBase64String((await PriceAsync(world, 1)).RowVersion);
        const string shape = "NetAssetValue must be above 0 and at most 99,999,999,999,999.9999, with at most 2 decimal places.";
        (string Action, object Body, string Field, string Message)[] cases =
        [
            ("release", new { reason = "  " }, "Reason", "Reason must be 1 to 500 characters."),
            ("pass", new { reason = new string('a', 501) }, "Reason", "Reason must be 1 to 500 characters."),
            ("stated-value", new { netAssetValue = 1m }, "Reason", "Reason must be 1 to 500 characters."),
            ("stated-value", new { netAssetValue = 0m, reason = "Nothing" }, "NetAssetValue", shape),
            ("stated-value", new { netAssetValue = 1.005m, reason = "Too fine" }, "NetAssetValue", shape),
            ("stated-value", new { netAssetValue = 0.01m, reason = "Too small" }, "NetAssetValue",
                "NetAssetValue does not give a price above 0 and at most 9,999,999,999 with the units on issue of this day.")
        ];
        foreach (var (action, body, field, message) in cases)
        {
            await FundHttp.ShouldRefuseAsync(await DecideAsync(world.Admin, world.FundId, Day(1), action, body), field, message);
        }

        var missing = await FundHttp.JsonAsync(
            await DecideAsync(world.Admin, world.FundId, Day(1), "pass", new { reason = "Note", rowVersion = (string?)null }), HttpStatusCode.BadRequest);
        missing.GetProperty("errors").TryGetProperty("RowVersion", out _).ShouldBeTrue();
        var stale = await DecideAsync(world.Admin, world.FundId, Day(1), "pass", new { reason = "Note", rowVersion = Convert.ToBase64String([1, 2, 3, 4, 5, 6, 7, 8]) });
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        var notADate = await TenantHttp.Send(
            HttpMethod.Post, $"{FundHttp.Path}/{world.FundId}/unit-prices/tuesday/pass", world.Admin, new { reason = "Note", rowVersion = before });
        await FundHttp.ShouldRefuseAsync(notADate, "Date", "Date must be a date as yyyy-MM-dd.");

        Convert.ToBase64String((await PriceAsync(world, 1)).RowVersion).ShouldBe(before);
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Monday);
    }

    [Test]
    public async Task ARecordThatIsNotHeld_TakesNoDecision_AndADayWithNoRecord_Returns404()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.RunAsync(0);

        foreach (var (action, body) in Bodies)
        {
            await FundHttp.ShouldRefuseAsync(await DecideAsync(world.Admin, world.FundId, Monday, action, body), "", "This price is not held.");
            (await DecideAsync(world.Admin, world.FundId, Day(1), action, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, action);
        }
    }

    /// <summary>R30: with no unit on issue there is nothing to divide a stated value by; a release publishes the launch
    /// price.</summary>
    [Test]
    public async Task ARecordOfTheBasisLaunch_TakesNoStatedValue_AndIsReleasedAtTheLaunchPrice()
    {
        var world = await FundUnitWorld.CreateAsync();
        await FundUnitDb.HoldAsync(world.FundId, await world.OpenHolderAsync(), Monday, 100m);
        await world.RunAsync(0);

        await FundHttp.ShouldRefuseAsync(
            await DecideAsync(world.Admin, world.FundId, Monday, "stated-value", Statement), "", "No unit is on issue, so no value can be stated.");
        var released = await DecideAsync(world.Admin, world.FundId, Monday, "release", new { reason = "The holding is corrected tomorrow" });

        released.StatusCode.ShouldBe(HttpStatusCode.NoContent, await released.Content.ReadAsStringAsync());
        (await FundUnitDb.PriceRowsAsync(world.FundId)).ShouldHaveSingleItem().Price.ShouldBe(1m);
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Monday);
    }

    /// <summary>R1: a TenantAdmin of the Tenant only.</summary>
    [Test]
    public async Task NobodyButATenantAdminOfTheTenant_SettlesAPrice()
    {
        var (world, _) = await IncompleteAsync();
        var south = await FundWorld.ForAsync("South Co", "south-co");

        foreach (var (action, body) in Bodies)
        {
            (await DecideAsync(null, world.FundId, Day(1), action, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, action);
            foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer, world.Fund.Officer, world.Fund.System })
            {
                (await DecideAsync(token, world.FundId, Day(1), action, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, action);
            }

            (await DecideAsync(south.Admin, world.FundId, Day(1), action, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, action);
            await FundHttp.ShouldRefuseAsync(
                await DecideAsync(world.Admin, world.FundId, Day(1), action, new { reason = "Note", netAssetValue = 1_000_000m, tenantId = Guid.NewGuid() }),
                "TenantId", "TenantId cannot be set.");
        }

        (await PriceAsync(world, 1)).Status.ShouldBe(UnitPriceStatus.Held);
    }

    private static IEnumerable<(string Action, object? Body)> Bodies =>
    [
        ("release", new { reason = "Note" }), ("stated-value", Statement), ("stated-value/approve", null), ("stated-value/withdraw", null),
        ("pass", new { reason = "Note" })
    ];
}
