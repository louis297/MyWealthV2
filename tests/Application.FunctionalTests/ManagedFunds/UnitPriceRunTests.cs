using System.Net;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundValuationDb;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R20 to R27 and R33 to R38 (docs/features/fund-units.md): the valuation run prices the unit of a managed
/// fund on each pricing day, right after the fund valuation of the day and before the accounts that hold it are valued.</summary>
[Parallelizable]
public class UnitPriceRunTests : TestBase
{
    /// <summary>§1.1, from the launch to the first held price.</summary>
    [Test]
    public async Task TheRunsOfTheExample_PriceEachPricingDay_AndWaitAtTheHeldOne()
    {
        var world = await FundUnitWorld.CreateAsync();
        decimal[] values =
        [
            1_000_000.00m, 1_004_180.00m, 1_020_291.54m, 1_019_870.25m, 1_021_402.10m, 1_021_616.26m, 1_021_616.26m,
            1_023_950.40m, 1_024_300.00m, 1_025_109.04m, 1_006_746.14m, 1_073_485.80m
        ];
        for (var day = 1; day < values.Length; day++)
        {
            if (values[day] != values[day - 1])
            {
                await world.ChangeAsync(day, values[day] - values[day - 1]);
            }
        }

        // The holding that the fund valuation of the second Thursday leaves out: here a USD account with no rate row.
        await world.AddDollarsAsync(10, 3_500m);
        await world.RunAsync(0);
        await FundUnitDb.IssueAsync(world.FundId, await world.OpenHolderAsync("First"), Monday, 600_000m);
        await FundUnitDb.IssueAsync(world.FundId, await world.OpenHolderAsync("Second"), Monday, 400_000m);

        await world.RunAsync(9);
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Day(9));
        var held = await world.RunAsync(10);

        Counts(held).ShouldBe((1, 0, 0, 1, 1));
        var prices = await FundUnitDb.PricesAsync(world.FundId);
        prices.Select(row => (row.Date, row.Status, row.Basis, row.UnitsOnIssue, row.NetAssetValue, row.WorkedOutPrice, row.MovePercent, row.Price))
            .ShouldBe([
                (Day(0), UnitPriceStatus.Published, UnitPriceBasis.Launch, 0m, values[0], null, null, 1.0000m),
                (Day(1), UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1_000_000m, values[1], 1.0042m, 0.42m, 1.0042m),
                (Day(2), UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1_000_000m, values[2], 1.0203m, 1.60m, 1.0203m),
                (Day(3), UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1_000_000m, values[3], 1.0199m, -0.04m, 1.0199m),
                (Day(4), UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1_000_000m, values[4], 1.0214m, 0.15m, 1.0214m),
                (Day(7), UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1_000_000m, values[7], 1.0240m, 0.25m, 1.0240m),
                (Day(8), UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1_000_000m, values[8], 1.0243m, 0.03m, 1.0243m),
                (Day(9), UnitPriceStatus.Published, UnitPriceBasis.NetAssetValue, 1_000_000m, values[9], 1.0251m, 0.08m, 1.0251m),
                (Day(10), UnitPriceStatus.Held, UnitPriceBasis.NetAssetValue, 1_000_000m, values[10], 1.0067m, -1.79m, null)
            ]);
        prices.SkipLast(1).ShouldAllBe(row => row.HoldReasons == UnitPriceHoldReasons.None && row.PublishedAt != null && row.DecisionKind == null);
        (prices[5].PreviousPrice, prices[5].PreviousPriceDate).ShouldBe((1.0214m, Day(4)));
        prices[^1].HoldReasons.ShouldBe(UnitPriceHoldReasons.IncompleteValuation);
        prices[^1].ValuationRunId.ShouldBe(held.Id);

        // Each record names the fund valuation it divided.
        var valuations = await FundValuationDb.StoredAsync(world.FundId);
        prices.Select(row => row.FundValuationId).ShouldBe(prices.Select(row => valuations.Single(valuation => valuation.Date == row.Date).Id));

        // R24, R25: a price row for each published day, and none for a weekend or for the held day.
        (await FundUnitDb.PriceRowsAsync(world.FundId)).Select(row => (row.AsOfDate, row.Price, row.Source, row.FetchedAt))
            .ShouldBe(prices.SkipLast(1).Select(row => (row.Date, row.Price!.Value, "UnitPrice", row.PublishedAt!.Value)));
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Day(9));

        // R35: the next day is not valued while the price is held.
        await ValuationHttp.AddRateAsync("USD", "NZD", Day(11), 1.6612m);
        Counts(await world.RunAsync(11)).ShouldBe((1, 0, 1, 0, 0));

        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Day(10));
        (await FundUnitDb.PricesAsync(world.FundId)).Count.ShouldBe(prices.Count);
    }

    /// <summary>R23: the move limit holds a price back, and only the fund that waits stops.</summary>
    [Test]
    public async Task AMoveAboveTheLimit_IsHeld_AndAFundWithNoUnitGoesOn()
    {
        var world = await FundUnitWorld.CreateAsync();
        var other = await FundOutsideHttp.InsertFundAsync(world.Fund.Tenant.Id, "North Growth Fund", "NZD");
        await StartOnAsync(other.PublicId, Monday);
        await world.LaunchAsync();
        await world.ChangeAsync(1, 50_100m);

        Counts(await world.RunAsync(2)).ShouldBe((2, 0, 1, 3, 0));

        var price = (await FundUnitDb.PricesAsync(world.FundId))[^1];
        (price.Date, price.Status, price.HoldReasons, price.WorkedOutPrice, price.MovePercent, price.Price)
            .ShouldBe((Day(1), UnitPriceStatus.Held, UnitPriceHoldReasons.PriceMove, 1.0501m, 5.01m, null));
        (await FundUnitDb.PriceRowsAsync(world.FundId)).Select(row => row.AsOfDate).ShouldBe([Monday]);
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Day(1));
        (await FundValuationDb.ValuedThroughAsync(other.PublicId)).ShouldBe(Day(2));
        (await FundUnitDb.PricedThroughAsync(other.PublicId)).ShouldBeNull();
        (await FundUnitDb.PricesAsync(other.PublicId)).ShouldBeEmpty();
    }

    /// <summary>R18, R23: units that an account holds and the register does not have, or the other way round.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ARegisterThatDiffersFromTheHoldings_HoldsThePrice(bool onTheRegister)
    {
        var world = await FundUnitWorld.CreateAsync();
        var holder = await world.OpenHolderAsync();
        await (onTheRegister
            ? FundUnitDb.IssueAsync(world.FundId, holder, Monday, 100m, holding: false)
            : FundUnitDb.HoldAsync(world.FundId, holder, Monday, 100m));

        await world.RunAsync(0);

        // No unit is on issue at the end of the day before, so the basis is the launch price either way.
        var price = (await FundUnitDb.PricesAsync(world.FundId)).ShouldHaveSingleItem();
        (price.Status, price.Basis, price.HoldReasons).ShouldBe((UnitPriceStatus.Held, UnitPriceBasis.Launch, UnitPriceHoldReasons.RegisterDiffers));
        (await FundUnitDb.PriceRowsAsync(world.FundId)).ShouldBeEmpty();
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBeNull();
    }

    /// <summary>R33: a day whose fund valuation was stored before the fund had a unit is never priced.</summary>
    [Test]
    public async Task AUnitSetUpAfterTheFundWasValued_IsPricedFromTheNextDay()
    {
        var world = await FundUnitWorld.CreateAsync(unit: false);
        await world.RunAsync(2);
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);

        await world.RunAsync(6);

        (await FundUnitDb.PricesAsync(world.FundId)).Select(row => (row.Date, row.Price)).ShouldBe([(Day(3), 1m), (Day(4), 1m)]);
        // R12: a weekend is settled with no record.
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Day(6));
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Day(6));
    }

    /// <summary>R10, R12: the row of the day says whether it is priced, and with how many decimals.</summary>
    [Test]
    public async Task TheSettingsOfTheDay_DecideTheDaysAndTheDecimals()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.ChangeAsync(1, 4_180m);
        var later = await FundUnitHttp.AddSettingsAsync(
            world.Admin, world.FundId, ValuationHttp.Today.AddDays(1), new { priceDecimals = 2, pricingWeekdays = new[] { "Wednesday", "Saturday" } });
        await FundUnitDb.SetEffectiveFromAsync(later, Day(2));

        await world.RunAsync(6);

        var prices = await FundUnitDb.PricesAsync(world.FundId);
        prices.Select(row => (row.Date, row.PriceDecimals, row.Price)).ShouldBe(
            [(Day(0), 4, 1m), (Day(1), 4, 1.0042m), (Day(2), 2, 1.00m), (Day(5), 2, 1.00m)]);
        prices.Select(row => row.UnitPricingSettingsId).Distinct().Count().ShouldBe(2);
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Day(6));
    }

    /// <summary>R26: what is learned later shows in the price of a later day.</summary>
    [Test]
    public async Task ALateBooking_ChangesNoPublishedPrice()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.RunAsync(2);
        var prices = await FundUnitDb.PricesAsync(world.FundId);
        var rows = await FundUnitDb.PriceRowsAsync(world.FundId);
        prices.Count.ShouldBe(3);

        await world.ChangeAsync(1, 10_000m);
        await world.RunAsync(3);

        var after = await FundUnitDb.PricesAsync(world.FundId);
        after.Take(3).Select(row => (row.Date, row.Price, Convert.ToBase64String(row.RowVersion)))
            .ShouldBe(prices.Select(row => (row.Date, row.Price, Convert.ToBase64String(row.RowVersion))));
        (await FundUnitDb.PriceRowsAsync(world.FundId)).Take(3).Select(row => (row.AsOfDate, row.Price, row.FetchedAt))
            .ShouldBe(rows.Select(row => (row.AsOfDate, row.Price, row.FetchedAt)));
        (after[^1].Date, after[^1].Price).ShouldBe((Day(3), 1.01m));
    }

    /// <summary>R38: the day is rolled back whole, and the next run takes it again.</summary>
    [Test]
    public async Task AFailureOfThePrice_RollsTheFundValuationOfTheDayBack()
    {
        var world = await FundUnitWorld.CreateAsync();

        Counts(await FundUnitDb.RunFailingAsync(world.Fund.Tenant.Id, Day(2), Day(1))).ShouldBe((1, 1, 0, 1, 0));

        (await FundValuationDb.StoredAsync(world.FundId)).Select(row => row.Date).ShouldBe([Monday]);
        (await FundValuationDb.ValuedThroughAsync(world.FundId)).ShouldBe(Monday);
        (await FundUnitDb.PricedThroughAsync(world.FundId)).ShouldBe(Monday);
        (await FundUnitDb.PriceRowsAsync(world.FundId)).Select(row => row.AsOfDate).ShouldBe([Monday]);

        Counts(await world.RunAsync(2)).ShouldBe((1, 0, 0, 2, 0));
        (await FundUnitDb.PriceRowsAsync(world.FundId)).Select(row => row.AsOfDate).ShouldBe([Monday, Day(1), Day(2)]);
    }

    /// <summary>R34, R36, R37: the funds are priced before the accounts that hold their units are valued, and only those wait
    /// for a held price.</summary>
    [Test]
    public async Task AnAccountThatHoldsUnits_IsValuedAtThePriceOfTheDay_InTheSameRun_AndWaitsForAHeldOne()
    {
        var world = await FundUnitWorld.CreateAsync();
        var holder = await world.LaunchAsync();
        var other = await world.OpenHolderAsync("Cash only");
        await world.ChangeAsync(1, 4_180m);
        await world.ChangeAsync(2, 60_000m);

        var run = await world.RunAsync(3);

        var stored = (await ValuationRunDb.StoredAsync(holder)).ShouldHaveSingleItem();
        (stored.Date, stored.Total, stored.Complete).ShouldBe((Day(1), 1_004_200m, true));
        var line = stored.Lines.ShouldHaveSingleItem();
        (line.PriceAmount, line.PriceDate, line.PriceSource).ShouldBe((1.0042m, Day(1), "UnitPrice"));
        (await ValuationRunDb.ValuedThroughAsync(holder)).ShouldBe(Day(1));
        (await ValuationRunDb.ValuedThroughAsync(other)).ShouldBe(Day(3));

        // The fund account, the holder and the other account; the fund stored two days and waits at the third.
        (run.AccountsProcessed, run.AccountsFailed, run.AccountsWaiting, run.DaysValued).ShouldBe((3, 0, 1, 7));
        Counts(run).ShouldBe((1, 0, 1, 2, 0));
        (run.UnitPricesPublished, run.UnitPricesHeld).ShouldBe((1, 1));
        var item = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, $"/valuation-runs/{run.PublicId}", world.Admin), HttpStatusCode.OK);
        new[] { "accountsWaiting", "unitPricesPublished", "unitPricesHeld" }
            .Select(field => item.TryGetProperty(field, out var count) ? count.GetInt32() : -1).ShouldBe([1, 1, 1]);

        // The next run finds the price still held, and the holder with no day to store.
        var again = await world.RunAsync(3);
        (again.AccountsWaiting, again.DaysValued, again.UnitPricesHeld).ShouldBe((1, 0, 0));
    }

    /// <summary>R27, R36, R40: on a day with no price of its own a unit is valued at the last one, up to 6 days old.</summary>
    [Test]
    public async Task ADayThatIsNotAPricingDay_ValuesTheUnitsAtTheLastPrice()
    {
        var world = await FundUnitWorld.CreateAsync(settings: new { pricingWeekdays = new[] { "Monday" } });
        var holder = await world.LaunchAsync();

        (await world.RunAsync(6)).AccountsWaiting.ShouldBe(0);

        var stored = await ValuationRunDb.StoredAsync(holder);
        stored.Select(row => (row.Date, row.Total, row.Complete)).ShouldBe(Enumerable.Range(1, 6).Select(day => (Day(day), 1_000_000m, true)));
        stored.ShouldAllBe(row => row.Lines[0].PriceDate == Monday);
    }
}
