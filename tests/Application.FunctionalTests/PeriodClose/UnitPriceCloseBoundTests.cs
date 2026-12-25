using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;
using static MyWealthV2.Application.FunctionalTests.PeriodClose.PeriodCloseHttp;

namespace MyWealthV2.Application.FunctionalTests.PeriodClose;

/// <summary>Fund units R39 (docs/features/fund-units.md): a period is closed at most through the day whose unit price is
/// settled for every managed fund of the Tenant.</summary>
[Parallelizable]
public class UnitPriceCloseBoundTests : TestBase
{
    private static string Text(int day) => Day(day).ToString("yyyy-MM-dd");

    private static string Refusal(string fund, int day) =>
        $"The unit price of {fund} is not settled for {Text(day)} yet. The period can be closed through {Text(day - 1)}.";

    [Test]
    public async Task AClose_StopsBeforeADayWhoseUnitPriceIsNotSettled()
    {
        var world = await FundUnitWorld.CreateAsync();
        await world.LaunchAsync();
        await world.ChangeAsync(2, 60_000m);
        await world.RunAsync(2);

        // Wednesday is held, so Tuesday is the last day that can be closed.
        foreach (var day in new[] { 2, 3 })
        {
            (await RefusalAsync(await ChangeAsync(world.Admin, new { closedThrough = Text(day) }), "ClosedThrough"))
                .ShouldBe([Refusal("North Balanced Fund", 2)]);
        }

        await CloseAsync(world.Admin, Text(1));
        (await ClosedThroughAsync(world.Admin, "north-advisory")).ShouldBe(Text(1));
        (await FundUnitHttp.DecideAsync(world.Admin, world.FundId, Day(2), "release", new { reason = "Checked" })).EnsureSuccessStatusCode();
        await CloseAsync(world.Admin, Text(2));
    }

    [Test]
    public async Task WithSeveralFunds_TheEarliestDayIsNamed_AndAReopeningIsNeverRefused()
    {
        var world = await FundUnitWorld.CreateAsync(unit: false);
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundValuationDb.StartOnAsync(second, Day(1));

        // A fund with no unit bounds nothing.
        await CloseAsync(world.Admin, Text(7));
        await FundUnitHttp.SetUpAsync(world.Admin, second, new { symbol = "NGF" });
        await ReopenAsync(world.Admin, Text(4));
        (await RefusalAsync(await ChangeAsync(world.Admin, new { closedThrough = Text(5) }), "ClosedThrough"))
            .ShouldBe([Refusal("North Growth Fund", 1)]);

        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        (await RefusalAsync(await ChangeAsync(world.Admin, new { closedThrough = Text(5) }), "ClosedThrough"))
            .ShouldBe([Refusal("North Balanced Fund", 0)]);

        // The funds of another Tenant bound nothing.
        var south = await FundWorld.ForAsync("South Co", "south-co");
        await CloseAsync(south.Admin, Text(5));
    }
}
