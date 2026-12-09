using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>
/// Trade-confirmation R4, R12, R13, R23: the handler of <c>OrderFillBroken</c>. A notice follows its confirmation, not the
/// switch; one fill has at most one notice.
/// </summary>
[Parallelizable]
public class QueueTradeCancellationTests : TestBase
{
    private static readonly DateTimeOffset RunAt = new(2026, 12, 11, 9, 30, 0, TimeSpan.Zero);

    private static InMemoryBrokerFeed Feed => BrokerHttp.Feed;

    /// <summary>North with the report on for Ned and a fill of 4 ACME posted, its events delivered.</summary>
    private static async Task<(OrderWorld World, Guid OrderId, string FillReport)> PostedAsync(bool turnedOn = true)
    {
        var world = await OrderWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        if (turnedOn)
        {
            await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: true);
        }

        var (orderId, fillReport) = await BrokenTradeTests.FilledAsync(world, 4m);
        await DeliverEventsAsync();
        return (world, orderId, fillReport);
    }

    private static async Task BreakAsync(Guid orderId, string fillReport)
    {
        Feed.AddBroken(orderId, fillReport);
        await BrokerHttp.RunReportsAsync();
        await DeliverEventsAsync();
    }

    [Test]
    public async Task ABreakOfAConfirmedFill_MakesANotice_WithTheSnapshotAndTheKey()
    {
        var (world, orderId, fillReport) = await PostedAsync();

        await BreakAsync(orderId, fillReport);

        var fill = await FillAsync(orderId);
        fill.BreakOutcome.ShouldBe(FillBreakOutcome.Reversed);
        var executions = await ExecutionsAsync(world.Tenant.Id);
        executions.Select(row => row.EventKey).ShouldBe([$"{fill.PublicId:D}:Confirmation", $"{fill.PublicId:D}:Cancellation"]);
        var notice = executions[1];
        (notice.TriggerKind, notice.Status, notice.TriggeredByUserId).ShouldBe(("Event", "Queued", (int?)null));
        SnapshotOf(notice).ShouldBe((world.Customer.PublicId, orderId, fill.PublicId, "Cancellation"));
    }

    // R12: the switch is not read; a Customer who holds a confirmation is told.
    [Test]
    public async Task TheReportTurnedOffInBetween_StillMakesTheNotice()
    {
        var (world, orderId, fillReport) = await PostedAsync();
        await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: false);

        await BreakAsync(orderId, fillReport);

        (await ExecutionsAsync(world.Tenant.Id)).Select(row => row.EventKey!.Split(':')[1]).ShouldBe(["Confirmation", "Cancellation"]);
    }

    [Test]
    public async Task AFillWithNoConfirmation_GetsNoNotice()
    {
        var (world, orderId, fillReport) = await PostedAsync(turnedOn: false);
        await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: true);

        await BreakAsync(orderId, fillReport);

        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task AFillWithOnlyAFailedConfirmation_GetsNoNotice()
    {
        var (world, orderId, fillReport) = await PostedAsync();
        var confirmation = (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        await BatchHttp.SetExecutionStatusAsync(confirmation.PublicId, "Failed");

        await BreakAsync(orderId, fillReport);

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem().PublicId.ShouldBe(confirmation.PublicId);
    }

    // R4, R12: a break that is not applied still makes a notice.
    [Test]
    public async Task ABreakThatIsNotApplied_MakesANotice_ThatSaysSo()
    {
        var (world, orderId, fillReport) = await PostedAsync();
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Accounts.IgnoreQueryFilters().Where(row => row.PublicId == world.AccountId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Status, AccountStatus.Closed));
        }

        await BreakAsync(orderId, fillReport);

        (await FillAsync(orderId)).BreakOutcome.ShouldBe(FillBreakOutcome.NotApplied);
        var notice = (await ExecutionsAsync(world.Tenant.Id)).Last();
        notice.EventKey!.ShouldEndWith(":Cancellation");
        await FixedClockReportJob.ExecuteAsync(notice.PublicId, RunAt);
        (await PerformanceReportHttp.ReadExecutionAsync(notice.PublicId)).Status.ShouldBe("Succeeded");
        (await PdfTextAsync(world.Tenant.PublicId, notice.PublicId))
            .ShouldContain("The entries of this trade are still in your account. North Advisory is correcting your account.");
    }

    // R4: a Pending fill that is broken raises nothing and makes nothing.
    [Test]
    public async Task APendingFillThatIsBroken_MakesNothing()
    {
        var world = await OrderWorld.CreateAsync(funding: 1055.25m);
        await GrantAsync(world.Tenant.PublicId);
        await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: true);
        var orderId = await world.PlaceAsync("Buy", 10m);
        await BrokerHttp.SendAsync();
        var fillReport = Feed.AddFill(orderId, 10m, 110m);
        await BrokerHttp.RunReportsAsync();

        await BreakAsync(orderId, fillReport.Id!);

        (await FillAsync(orderId)).BreakOutcome.ShouldBe(FillBreakOutcome.NotPosted);
        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
    }

    // R7: one fill has at most one notice.
    [Test]
    public async Task ASecondDelivery_MakesNoSecondNotice()
    {
        var (world, orderId, fillReport) = await PostedAsync();
        await BreakAsync(orderId, fillReport);

        await RedeliverAsync<OrderFillBroken>();

        (await ExecutionsAsync(world.Tenant.Id)).Count.ShouldBe(2);
    }

    // R14, R23: the notice of a reversed buy; the confirmation stays as it was.
    [Test]
    public async Task TheNoticeOfAReversedBuy_SaysWhatWasPaidBack_AndTheConfirmationStays()
    {
        var (world, orderId, fillReport) = await PostedAsync();
        var confirmation = (await ExecutionsAsync(world.Tenant.Id)).Single();
        await FixedClockReportJob.ExecuteAsync(confirmation.PublicId, RunAt.AddDays(-1));
        var confirmed = await PdfTextAsync(world.Tenant.PublicId, confirmation.PublicId);

        await BreakAsync(orderId, fillReport);
        var notice = (await ExecutionsAsync(world.Tenant.Id)).Last();
        await FixedClockReportJob.ExecuteAsync(notice.PublicId, RunAt);

        var text = await PdfTextAsync(world.Tenant.PublicId, notice.PublicId);
        foreach (var line in new[]
                 {
                     "Trade Cancellation Notice", "Reason given by the broker: Broken by the exchange", "The trade as it was confirmed",
                     "was paid back into your account.", "405.48 USD", "Reference of the reversal",
                     "This tells you that the broker cancelled a trade North Advisory had confirmed to you. It is not advice.",
                     "This is what was known at 2026-12-11 09:30 (UTC)."
                 })
        {
            text.ShouldContain(line);
        }

        (await PdfTextAsync(world.Tenant.PublicId, confirmation.PublicId)).ShouldBe(confirmed);
    }
}
