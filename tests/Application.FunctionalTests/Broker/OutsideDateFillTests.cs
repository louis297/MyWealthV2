using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Broker;

/// <summary>
/// Outside-date booking R11, R19, R22, R35 (example 4): a fill processed after its trade date is booked at the last
/// instant of that date while it is an open day of the Account and the entry fits there; a sale booked there releases
/// the average of its own place. The fill's <c>postedAt</c> stays the platform time.
/// </summary>
[Parallelizable]
public class OutsideDateFillTests : TestBase
{
    private static readonly DateOnly Today = LedgerDay.Of(DateTimeOffset.UtcNow);
    private static DateOnly Yesterday => Today.AddDays(-1);

    private static InMemoryBrokerFeed Feed => BrokerHttp.Feed;

    /// <summary>An order world whose account was funded five days ago, so that yesterday is an open day.</summary>
    private static async Task<OrderWorld> OpenedEarlierAsync(decimal funding = 5000.00m, decimal price = 22m)
    {
        var world = await OrderWorld.CreateAsync(funding: funding, price: price, feeSchedule: false);
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));
        return world;
    }

    /// <summary>Places, sends and fills an order of the whole quantity, and processes the report.</summary>
    private static async Task<(Order Order, OrderFill Fill, Transaction? Transaction)> FillAsync(
        OrderWorld world,
        string side,
        decimal quantity,
        decimal price,
        DateOnly tradeDate,
        Guid? instrumentId = null)
    {
        var id = await world.PlaceAsync(side, quantity, instrumentId);
        await BrokerHttp.SendAsync();
        Feed.AddFill(id, quantity, price, tradeDate: tradeDate);
        await BrokerHttp.RunReportsAsync();
        return await ReadAsync(id);
    }

    private static async Task<(Order Order, OrderFill Fill, Transaction? Transaction)> ReadAsync(Guid orderId)
    {
        var order = await OrderHttp.OrderAsync(orderId);
        var fill = order.Fills.ShouldHaveSingleItem();
        if (fill.TransactionId is not { } transactionId)
        {
            return (order, fill, null);
        }

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var transaction = await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.CashLegs)
            .Include(row => row.SecurityLegs)
            .SingleAsync(row => row.Id == transactionId);
        return (order, fill, transaction);
    }

    /// <summary>G1 of example 4 on Monday at 23:50, and T2 (here a buy of 30 at 22.00, cost 660) now.</summary>
    private static async Task<OrderWorld> Example4Async()
    {
        var world = await OpenedEarlierAsync();
        var (_, _, g1) = await FillAsync(world, "Buy", 50m, 20m, Today);
        await ValuationHttp.SetBookedAtAsync(g1!.PublicId, new DateTimeOffset(Yesterday.ToDateTime(new TimeOnly(23, 50)), TimeSpan.Zero));
        await FillAsync(world, "Buy", 30m, 22m, Today);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((80m, 1660m));
        return world;
    }

    [Test]
    public async Task Example4_TheSaleOf40_IsBookedOnItsTradeDate_AndReleasesTheAverageOfThatDay()
    {
        var world = await Example4Async();
        var before = DateTimeOffset.UtcNow;

        var (_, fill, sell) = await FillAsync(world, "Sell", 40m, 22m, Yesterday);

        sell.ShouldNotBeNull();
        sell.BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        sell.SecurityLegs.ShouldHaveSingleItem().CostAmount.ShouldBe(-800m);
        fill.PostedAt!.Value.ShouldBeGreaterThanOrEqualTo(before);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((40m, 860m));
        (await LedgerReplayHttp.RecordCountAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task Example4_TheSaleOf70_DoesNotFitOnItsTradeDate_AndIsBookedAtThePlatformTime()
    {
        var world = await Example4Async();
        var before = DateTimeOffset.UtcNow;

        var (_, fill, sell) = await FillAsync(world, "Sell", 70m, 22m, Yesterday);

        sell.ShouldNotBeNull();
        sell.BookedAt.ShouldBeGreaterThanOrEqualTo(before);
        sell.BookedAt.ShouldBe(fill.PostedAt!.Value);
        sell.SecurityLegs.ShouldHaveSingleItem().CostAmount.ShouldBe(-1452.50m);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((10m, 207.50m));
    }

    [Test]
    public async Task ABuyThatYesterdaysBalanceDoesNotCover_IsBookedAtThePlatformTime()
    {
        var world = await OpenedEarlierAsync(funding: 0m, price: 100m);
        (await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 5000.00m)).IsSuccessStatusCode.ShouldBeTrue();
        var before = DateTimeOffset.UtcNow;

        var (_, fill, buy) = await FillAsync(world, "Buy", 10m, 100m, Yesterday);

        buy.ShouldNotBeNull();
        buy.BookedAt.ShouldBeGreaterThanOrEqualTo(before);
        buy.BookedAt.ShouldBe(fill.PostedAt!.Value);
    }

    [Test]
    public async Task ABuyThatYesterdaysBalanceCovers_IsBookedOnItsTradeDate()
    {
        var world = await OpenedEarlierAsync(price: 100m);

        var (_, fill, buy) = await FillAsync(world, "Buy", 10m, 100m, Yesterday);

        buy.ShouldNotBeNull();
        buy.BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        fill.PostedAt!.Value.ShouldBeGreaterThan(buy.BookedAt);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((10m, 1000m));
    }

    /// <summary>R29 (example 5): an action of the Instrument that became effective after the candidate fixed its
    /// entitlements without the fill, so the fill is booked at the platform time.</summary>
    [Test]
    public async Task AFillDatedYesterday_InAnInstrumentWhoseActionBecameEffectiveToday_IsBookedAtThePlatformTime()
    {
        var world = await OpenedEarlierAsync(price: 100m);
        var id = await world.PlaceAsync("Buy", 10m);
        await BrokerHttp.SendAsync();
        await InsertEffectiveSplitAsync(world);
        Feed.AddFill(id, 10m, 100m, tradeDate: Yesterday);
        var before = DateTimeOffset.UtcNow;

        await BrokerHttp.RunReportsAsync();

        var (_, fill, buy) = await ReadAsync(id);
        buy.ShouldNotBeNull();
        buy.BookedAt.ShouldBeGreaterThanOrEqualTo(before);
        buy.BookedAt.ShouldBe(fill.PostedAt!.Value);
    }

    /// <summary>A split of the world's Instrument, made effective now and not applied, written straight to the
    /// database so that no order is cancelled.</summary>
    private static async Task InsertEffectiveSplitAsync(OrderWorld world)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var instrument = await db.Instruments.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == world.InstrumentId);
        var action = CorporateAction.Enter(
            world.Tenant.Id, instrument.Id, CorporateActionKind.Split, new CorporateActionRatio(2, 1), Today, null, null, "Test split");
        action.MakeEffective(DateTimeOffset.UtcNow);
        action.CreatedBy = "test";
        db.CorporateActions.Add(action);
        await db.SaveChangesAsync();
    }

    /// <summary>R15, R21: a fill that waits <c>Pending</c> is decided again when it is posted, and a sale in another
    /// currency booked on its trade date takes the rate of that date.</summary>
    [Test]
    public async Task APendingSellInAnotherCurrency_PostedLater_TakesItsTradeDate_AndTheRateOfThatDate()
    {
        var world = await OrderWorld.CreateAsync(feeSchedule: false);
        await FxConversionTests.DeleteRatesAsync();
        var kiwi = await OrderHttp.CreateInstrumentAsync(world.TenantAdmin, "KIWI", "NZD", 10m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, kiwi, 20m, price: 10m);
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));
        var (order, waiting, _) = await FillAsync(world, "Sell", 5m, 9.8m, Yesterday, kiwi);
        (waiting.Status, waiting.HoldReason).ShouldBe((OrderFillStatus.Pending, (FillHoldReason?)FillHoldReason.NoFxRate));
        await FxConversionTests.SetRateAsync("NZD", "USD", 0.6m, Yesterday);
        await FxConversionTests.SetRateAsync("NZD", "USD", 0.7m, Today);
        var before = DateTimeOffset.UtcNow;

        await BrokerHttp.PostFillsAsync();

        var (_, fill, sell) = await ReadAsync(order.PublicId);
        sell.ShouldNotBeNull();
        sell.BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        sell.CashLegs.Single(leg => leg.Role == CashLegRole.Principal).Amount.ShouldBe(29.40m);
        fill.PostedAt!.Value.ShouldBeGreaterThanOrEqualTo(before);
    }
}
