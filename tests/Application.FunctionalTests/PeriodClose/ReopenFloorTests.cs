using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.PeriodClose.PeriodCloseHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ClosedDayWorld;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationRunDb;

namespace MyWealthV2.Application.FunctionalTests.PeriodClose;

/// <summary>
/// Closed-day valuations R15–R17, R25 and §8.2: a reopening cannot move the close date back before the stored-through
/// date of the Tenant, the latest <c>valuedThrough</c> of its External accounts. Example 2 of §1.1 through the API.
/// </summary>
[Parallelizable]
public class ReopenFloorTests : TestBase
{
    private const string MarchFloor =
        "The close date cannot move back before 2026-03-31 (UTC): valuations of External accounts are stored through that day.";

    [Test]
    public async Task Example2_AReopeningStopsAtAStoredDay_UntilTheRunItCanBeUndone_AndACloseHasNoFloor()
    {
        var world = await CreateAsync();
        await CloseAsync(world.Token, "2026-03-31");
        await RunAsync(world.Tenant.Id, Day(4, 8));

        // Monday 20 April: C2 of period-close example 3 is now refused, with the body of §8.2; nothing is written.
        var c2 = await ChangeAsync(world.Token, new { closedThrough = "2026-02-28", note = "Sale of 20 March has the wrong quantity" });
        var content = await c2.Content.ReadAsStringAsync();
        c2.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using (var json = JsonDocument.Parse(content))
        {
            json.RootElement.GetProperty("status").GetInt32().ShouldBe(400);
            json.RootElement.GetProperty("errors").EnumerateObject().Select(error => error.Name).ShouldBe(["ClosedThrough"]);
            json.RootElement.GetProperty("errors").GetProperty("ClosedThrough").EnumerateArray()
                .Select(message => message.GetString()).ShouldBe([MarchFloor]);
        }

        (await RefusalAsync(await ChangeAsync(world.Token, new { closedThrough = (string?)null, note = "Open everything" }), "ClosedThrough"))
            .ShouldBe([MarchFloor]);
        (await ClosedThroughAsync(world.Token, "north-advisory")).ShouldBe("2026-03-31");
        (await ListAsync(world.Token)).GetProperty("totalCount").GetInt32().ShouldBe(1);

        // Friday 8 May: F1, F2 and F3 are accepted; no External account has a stored day after 31 March yet.
        await CloseAsync(world.Token, "2026-04-30");
        await ReopenAsync(world.Token, "2026-03-31", "April is not reconciled yet");
        await CloseAsync(world.Token, "2026-04-30");

        var run = await RunAsync(world.Tenant.Id, Day(5, 6));
        run.DaysValued.ShouldBe(30 + 25 + 28);
        (await ValuedThroughAsync(world.E1)).ShouldBe(Day(4, 30));
        (await ValuedThroughAsync(world.E2)).ShouldBe(Day(4, 30));
        var april14 = (await StoredAsync(world.E1)).Single(row => row.Date == Day(4, 14));
        var line = april14.Lines.Single();
        (april14.Cash, line.Quantity, line.PriceAmount, line.Value, april14.Total, line.Cost, line.UnrealisedGain)
            .ShouldBe((4_920.00m, 40m, (decimal?)16.20m, (decimal?)648.00m, 5_568.00m, (decimal?)400.00m, (decimal?)248.00m));

        // Monday 11 May: the floor is now 30 April.
        (await RefusalAsync(await ChangeAsync(world.Token, new { closedThrough = "2026-04-15", note = "Check April" }), "ClosedThrough"))
            .ShouldBe(["The close date cannot move back before 2026-04-30 (UTC): valuations of External accounts are stored through that day."]);
        (await ClosedThroughAsync(world.Token, "north-advisory")).ShouldBe("2026-04-30");
        (await ListAsync(world.Token)).GetProperty("totalCount").GetInt32().ShouldBe(4);
    }

    [Test]
    public async Task AReopeningToTheStoredThroughDateItself_IsAccepted()
    {
        var world = await CreateAsync();
        await CloseAsync(world.Token, "2026-03-31");
        await RunAsync(world.Tenant.Id, Day(4, 8));
        await CloseAsync(world.Token, "2026-04-08");

        await ReopenAsync(world.Token, "2026-03-31");

        (await ClosedThroughAsync(world.Token, "north-advisory")).ShouldBe("2026-03-31");
    }

    [Test]
    public async Task TheStoredDaysOfACustodialAccount_AndThoseOfAnotherTenant_DoNotBoundAReopening()
    {
        var north = await CreateAsync();
        await CloseAsync(north.Token, "2026-03-31");
        await RunAsync(north.Tenant.Id, Day(4, 8));
        var (south, _, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example",
            adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var custodial = await AccountHttp.OpenAccountAsync(southTokens.AccessToken, southCustomer.PublicId, "K2", "Brokerage", "USD");
        await MakeCustodialAsync(custodial, new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero));
        await CloseAsync(southTokens.AccessToken, "2026-03-31");
        await RunAsync(south.Id, Day(4, 8));
        (await ValuedThroughAsync(custodial)).ShouldBe(Day(4, 8));

        await ReopenAsync(southTokens.AccessToken, "2026-02-28");
        await ReopenAsync(southTokens.AccessToken, null);

        (await ClosedThroughAsync(southTokens.AccessToken, "south-advisory")).ShouldBeNull();
        (await ClosedThroughAsync(north.Token, "north-advisory")).ShouldBe("2026-03-31");
        (await RefusalAsync(await ChangeAsync(north.Token, new { closedThrough = "2026-02-28", note = "Again" }), "ClosedThrough"))
            .ShouldBe([MarchFloor]);
    }
}
