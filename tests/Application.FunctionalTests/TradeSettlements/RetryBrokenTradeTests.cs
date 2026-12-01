using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.TaxYears;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.BankReconciliations.BankReconciliationHttp;

namespace MyWealthV2.Application.FunctionalTests.TradeSettlements;

/// <summary>
/// Broken-trade-retry §1.1 and R1–R18: a TenantAdmin has a break held with <c>PeriodClosed</c> tried again after a
/// reopening. The fill is moved into March 2026 and the Tenant closed through 31 March, as in the tests of period close.
/// </summary>
[Parallelizable]
public class RetryBrokenTradeTests : TestBase
{
    private const string StillClosed =
        "This trade is booked in a period that is closed through 2026-03-31 (UTC). Move the close date back to 2026-03-29 or earlier, then try again.";

    private const string OnlyPeriodClosed = "Only a trade that was held because its period was closed can be tried again.";

    private static InMemoryBrokerFeed Feed => BrokerHttp.Feed;

    private static readonly DateTimeOffset March30 = new(2026, 3, 30, 1, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Access_NoBearer401_Adviser_Customer_SystemAdmin_AndADisabledTenant403_ATenantIdOrNoRowVersion400_AStaleOne409()
    {
        var world = await OrderWorld.CreateAsync();
        var id = await HeldAsync(world);
        var order = await OrderHttp.OrderAsync(id);
        var system = await AccountHttp.SignInSystemAdmin();
        var path = Path(order);
        var body = new { rowVersion = Convert.ToBase64String(order.RowVersion) };

        (await TenantHttp.Send(HttpMethod.Post, path, null, body)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await TenantHttp.Send(HttpMethod.Post, path, world.Adviser, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantHttp.Send(HttpMethod.Post, path, world.CustomerToken, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantHttp.Send(HttpMethod.Post, path, system.AccessToken, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var withTenant = await TenantHttp.Send(
            HttpMethod.Post, path, world.TenantAdmin, new { rowVersion = body.rowVersion, tenantId = world.Tenant.PublicId });
        (await CustodialHttp.ErrorsAsync(withTenant)).ShouldContainKey("TenantId");
        var noRowVersion = await TenantHttp.Send(HttpMethod.Post, path, world.TenantAdmin, new { });
        (await CustodialHttp.ErrorsAsync(noRowVersion)).ShouldContainKey("RowVersion");
        (await TenantHttp.Send(HttpMethod.Post, path, world.TenantAdmin, new { rowVersion = OrderHttp.StaleRowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        await TenantDisabler.DisableAsync(world.Tenant.Id);
        (await TenantHttp.Send(HttpMethod.Post, path, world.TenantAdmin, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await OrderHttp.OrderAsync(id)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.PeriodClosed);
    }

    [Test]
    public async Task AnOrderOfAnotherTenant_AFillOfAnotherOrder_AndAMissingFill_Return404()
    {
        var world = await OrderWorld.CreateAsync();
        var id = await HeldAsync(world);
        var order = await OrderHttp.OrderAsync(id);
        var (otherId, _) = await BrokenTradeTests.FilledAsync(world, 2m);
        var other = await OrderHttp.OrderAsync(otherId);
        var south = await OrderWorld.CreateAsync("South Advisory", "south-advisory");
        var body = new { rowVersion = Convert.ToBase64String(order.RowVersion) };

        (await TenantHttp.Send(HttpMethod.Post, Path(order), south.TenantAdmin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(
                HttpMethod.Post, $"/orders/{order.PublicId}/fills/{other.Fills.Single().PublicId}/retry-break", world.TenantAdmin, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Post, $"/orders/{order.PublicId}/fills/{Guid.NewGuid()}/retry-break", world.TenantAdmin, body))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Example1_StillClosed400_ThenAfterTheReopeningTheReversal_ThenNoBreakWaits400_ThenACloseAgain()
    {
        var world = await OrderWorld.CreateAsync();
        var id = await HeldAsync(world);
        var fillTransaction = await BrokenTradeDecisionTests.TransactionOfAsync(id);
        var before = await OrderHttp.OrderAsync(id);
        var cashBefore = (await world.CashAsync()).Cash;

        // Row 1: still closed.
        var row1 = await RetryAsync(world.TenantAdmin, id);
        row1.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(row1))["Status"].ShouldBe([StillClosed]);
        (await OrderHttp.OrderAsync(id)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.PeriodClosed);
        (await ReversalsAsync(world)).ShouldBeEmpty();

        // Row 2: the reopening. Row 3: the try.
        await PeriodCloseHttp.ReopenAsync(world.TenantAdmin, "2026-03-29", "Broken trade of 30 March");
        var startedAt = DateTimeOffset.UtcNow.AddSeconds(-1);
        var row3 = await RetryAsync(world.TenantAdmin, id);
        row3.StatusCode.ShouldBe(HttpStatusCode.NoContent, await row3.Content.ReadAsStringAsync());

        var reversal = (await ReversalsAsync(world)).ShouldHaveSingleItem();
        (reversal.SourceKind, reversal.SourcePublicId).ShouldBe((TransactionSourceKind.OrderFill, (Guid?)id));
        reversal.BookedAt.ShouldBeGreaterThanOrEqualTo(startedAt);
        (await PersonOfAsync(reversal.CreatedBy)).ShouldNotBeNull("the Reversal is created by the TenantAdmin, not the platform");
        (await world.CashAsync()).Cash.ShouldBe(cashBefore + before.PostedGross + before.FeeCharged);
        ((await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)) ?? (0m, 0m)).ShouldBe((0m, 0m));

        var stored = await OrderHttp.OrderAsync(id);
        var fill = stored.Fills.Single();
        (fill.BreakOutcome, fill.BreakHoldReason, fill.ReversalTransactionId).ShouldBe((
            (FillBreakOutcome?)FillBreakOutcome.Reversed, (FillBreakHoldReason?)null, (int?)reversal.Id));
        (stored.Status, stored.FilledQuantity, stored.PostedGross, stored.FeeCharged).ShouldBe((before.Status, before.FilledQuantity, 0m, 0m));
        var broken = (await OrderHttp.GetAsync(world.TenantAdmin, id)).GetProperty("fills")[0].GetProperty("break");
        (broken.GetProperty("outcome").GetString(), broken.GetProperty("holdReason").ValueKind, broken.GetProperty("reversalTransactionId").GetGuid())
            .ShouldBe(("Reversed", JsonValueKind.Null, reversal.PublicId));
        (broken.GetProperty("reason").GetString(), broken.GetProperty("resolvedBy").ValueKind).ShouldBe(("Broken by the exchange", JsonValueKind.Null));

        // Row 4: no break waits. Row 5: the close is accepted again.
        var row4 = await RetryAsync(world.TenantAdmin, id);
        (await CustodialHttp.ErrorsAsync(row4))["Status"].ShouldBe([OrderFill.NoBreakWaitsMessage]);
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin, "2026-03-31");

        // The tax year read of 2026 leaves the fill and its Reversal out.
        var year = await TaxYearHttp.ReadAsync(world.TenantAdmin, world.Customer.PublicId, 2026);
        year.GetProperty("holdings").EnumerateArray()
            .SelectMany(holding => holding.GetProperty("events").EnumerateArray())
            .Select(e => e.GetProperty("transactionId").GetGuid())
            .ShouldNotContain(fillTransaction);
    }

    [Test]
    public async Task Example2_ALaterSale_LeavesTheFillHeldAsLaterActivity_ASecondTryIsRefused_AndResolveByHandEndsIt()
    {
        var world = await OrderWorld.CreateAsync(funding: 100_000m, feeSchedule: false);
        var (f1, f1Fill) = await BrokenTradeDecisionTests.FillAsync(world, "Buy", 100m, 10m);
        var (f2, _) = await BrokenTradeDecisionTests.FillAsync(world, "Sell", 60m, 12m);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(f1), March30);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(f2), new DateTimeOffset(2026, 4, 1, 1, 0, 0, TimeSpan.Zero));
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin, "2026-03-31");
        Feed.AddBroken(f1, f1Fill);
        await BrokerHttp.RunReportsAsync();
        (await OrderHttp.OrderAsync(f1)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.PeriodClosed);
        await PeriodCloseHttp.ReopenAsync(world.TenantAdmin, "2026-03-29", "Broken trade of 30 March");
        var before = await OrderHttp.OrderAsync(f1);

        var first = await RetryAsync(world.TenantAdmin, f1);

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent, await first.Content.ReadAsStringAsync());
        var stored = await OrderHttp.OrderAsync(f1);
        (stored.Fills.Single().BreakOutcome, stored.Fills.Single().BreakHoldReason).ShouldBe((
            (FillBreakOutcome?)FillBreakOutcome.NotApplied, (FillBreakHoldReason?)FillBreakHoldReason.LaterActivity));
        (stored.PostedGross, stored.FeeCharged, stored.Status).ShouldBe((before.PostedGross, before.FeeCharged, before.Status));
        Convert.ToBase64String(stored.RowVersion).ShouldNotBe(Convert.ToBase64String(before.RowVersion));
        (await ReversalsAsync(world)).ShouldBeEmpty();
        (await OrderHttp.GetAsync(world.TenantAdmin, f1)).GetProperty("fills")[0].GetProperty("break").GetProperty("holdReason").GetString()
            .ShouldBe("LaterActivity");

        var second = await RetryAsync(world.TenantAdmin, f1);
        (await CustodialHttp.ErrorsAsync(second))["Status"].ShouldBe([OnlyPeriodClosed]);

        var resolve = await ResolveAsync(world.TenantAdmin, f1);
        resolve.StatusCode.ShouldBe(HttpStatusCode.NoContent, await resolve.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task ABrokenSellWhoseProceedsAreSpent_EndsInsufficientCash_AndAClosedAccount_EndsAccountClosed()
    {
        var (spent, sell) = await SpentClosedSaleAsync();
        await PeriodCloseHttp.ReopenAsync(spent.TenantAdmin, "2026-03-29", "Broken trade of 30 March");
        (await RetryAsync(spent.TenantAdmin, sell)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await OrderHttp.OrderAsync(sell)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.InsufficientCash);

        var world = await OrderWorld.CreateAsync("South Advisory", "south-advisory");
        var id = await HeldAsync(world);
        await OrderHttp.SetAccountStatusAsync(world.AccountId, AccountStatus.Closed);
        await PeriodCloseHttp.ReopenAsync(world.TenantAdmin, "2026-03-29", "Broken trade of 30 March");
        (await RetryAsync(world.TenantAdmin, id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await OrderHttp.OrderAsync(id)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.AccountClosed);
    }

    [Test]
    public async Task ATryOnAHoldingWithALaterSaleTheWalkCanPass_RestatesTheSale_WithOneRecordOfTheTenantAdmin()
    {
        var world = await OrderWorld.CreateAsync(funding: 100_000m, feeSchedule: false);
        var (f1, f1Fill) = await BrokenTradeDecisionTests.FillAsync(world, "Buy", 100m, 10m);
        var (f2, _) = await BrokenTradeDecisionTests.FillAsync(world, "Buy", 100m, 20m);
        var (f3, _) = await BrokenTradeDecisionTests.FillAsync(world, "Sell", 50m, 22m);
        var f3Transaction = await BrokenTradeDecisionTests.TransactionOfAsync(f3);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(f1), March30);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(f2), March30.AddHours(1));
        await ValuationHttp.SetBookedAtAsync(f3Transaction, new DateTimeOffset(2026, 4, 1, 1, 0, 0, TimeSpan.Zero));
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin, "2026-03-31");
        Feed.AddBroken(f1, f1Fill);
        await BrokerHttp.RunReportsAsync();
        await PeriodCloseHttp.ReopenAsync(world.TenantAdmin, "2026-03-29", "Broken trade of 30 March");
        var records = await BackdatedHttp.ReplayCountAsync(world.Tenant.Id);

        (await RetryAsync(world.TenantAdmin, f1)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await OrderHttp.OrderAsync(f1)).Fills.Single().BreakOutcome.ShouldBe(FillBreakOutcome.Reversed);
        (await LedgerReplayHttp.LegCostAsync(f3Transaction)).ShouldBe(-1000m);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((50m, 1000m));
        var reversal = (await ReversalsAsync(world)).ShouldHaveSingleItem();
        (await BackdatedHttp.ReplayCountAsync(world.Tenant.Id)).ShouldBe(records + 1);
        var record = (await BackdatedHttp.RecordsAsync(world.Tenant.Id)).Last();
        (record.Cause, record.CauseTransactionId).ShouldBe(("Reversal", (Guid?)reversal.PublicId));
        var person = await PersonOfAsync(reversal.CreatedBy);
        person.ShouldNotBeNull();
        record.RanByUserId.ShouldBe(person);
    }

    [Test]
    public async Task Row1_StillClosed_Returns400WithTheCloseDate_AndNothingChanges()
    {
        var world = await OrderWorld.CreateAsync();
        var id = await HeldAsync(world);
        var before = await OrderHttp.OrderAsync(id);

        var response = await RetryAsync(world.TenantAdmin, id);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response))["Status"].ShouldBe([StillClosed]);
        var stored = await OrderHttp.OrderAsync(id);
        (stored.Fills.Single().BreakOutcome, stored.Fills.Single().BreakHoldReason).ShouldBe((
            (FillBreakOutcome?)FillBreakOutcome.NotApplied, (FillBreakHoldReason?)FillBreakHoldReason.PeriodClosed));
        Convert.ToBase64String(stored.RowVersion).ShouldBe(Convert.ToBase64String(before.RowVersion));
        (await ReversalsAsync(world)).ShouldBeEmpty();
    }

    [Test]
    public async Task AFillThatIsNotBroken_Reversed_NotPosted_ResolvedByHand_OrHeldForAnotherReason_IsRefused()
    {
        var world = await OrderWorld.CreateAsync(funding: 20_000m);
        var (notBroken, _) = await BrokenTradeTests.FilledAsync(world, 4m);
        (await CustodialHttp.ErrorsAsync(await RetryAsync(world.TenantAdmin, notBroken)))["Status"].ShouldBe([OrderFill.NoBreakWaitsMessage]);

        var (reversed, reversedFill) = await BrokenTradeTests.FilledAsync(world, 2m);
        Feed.AddBroken(reversed, reversedFill);
        await BrokerHttp.RunReportsAsync();
        (await OrderHttp.OrderAsync(reversed)).Fills.Single().BreakOutcome.ShouldBe(FillBreakOutcome.Reversed);
        (await CustodialHttp.ErrorsAsync(await RetryAsync(world.TenantAdmin, reversed)))["Status"].ShouldBe([OrderFill.NoBreakWaitsMessage]);

        var notPosted = await world.PlaceAsync("Buy", 1m);
        await BrokerHttp.SendAsync();
        await OrderHttp.SetAccountStatusAsync(world.AccountId, AccountStatus.Closed);
        var pending = Feed.AddFill(notPosted, 1m, 100m);
        await BrokerHttp.RunReportsAsync();
        Feed.AddBroken(notPosted, pending.Id!);
        await BrokerHttp.RunReportsAsync();
        await OrderHttp.SetAccountStatusAsync(world.AccountId, AccountStatus.Open);
        (await OrderHttp.OrderAsync(notPosted)).Fills.Single().BreakOutcome.ShouldBe(FillBreakOutcome.NotPosted);
        (await CustodialHttp.ErrorsAsync(await RetryAsync(world.TenantAdmin, notPosted)))["Status"].ShouldBe([OrderFill.NoBreakWaitsMessage]);

        // R14: a PeriodClosed break resolved by hand cannot be tried again, also after a reopening.
        var resolved = await HeldAsync(world);
        (await ResolveAsync(world.TenantAdmin, resolved)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await PeriodCloseHttp.ReopenAsync(world.TenantAdmin, "2026-03-29", "Broken trade of 30 March");
        (await CustodialHttp.ErrorsAsync(await RetryAsync(world.TenantAdmin, resolved)))["Status"].ShouldBe([OrderFill.NoBreakWaitsMessage]);
        (await ReversalsAsync(world)).Count.ShouldBe(1);

        // A break the flow held for another reason: a broken sell whose proceeds are spent.
        var (spent, sell) = await SpentOpenSaleAsync();
        (await OrderHttp.OrderAsync(sell)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.InsufficientCash);
        (await CustodialHttp.ErrorsAsync(await RetryAsync(spent.TenantAdmin, sell)))["Status"].ShouldBe([OnlyPeriodClosed]);
    }

    [Test]
    public async Task AfterATryThatReversed_TheBreakNoLongerStopsAClosure_ABrokenSellIsNotUnsettled_AndTheReconciliationHasNoItem()
    {
        // A buy of 20 and a sell of 10 of it, both booked in the closed period; the proceeds of the sell are not spent.
        var world = await OrderWorld.CreateAsync();
        var (buy, _) = await BrokenTradeDecisionTests.FillAsync(world, "Buy", 20m, 100m);
        var (sell, sold) = await BrokenTradeDecisionTests.FillAsync(world, "Sell", 10m, 99m);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(buy), March30);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(sell), March30.AddHours(1));
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin, "2026-03-31");
        Feed.AddBroken(sell, sold);
        await BrokerHttp.RunReportsAsync();
        (await CustodialHttp.ErrorsAsync(await CustodialHttp.CloseAsync(world.TenantAdmin, world.AccountId)))["AccountId"]
            .ShouldContain("A broken trade on this account waits for a decision.");
        await PeriodCloseHttp.ReopenAsync(world.TenantAdmin, "2026-03-29", "Broken trade of 30 March");

        (await RetryAsync(world.TenantAdmin, sell)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await OrderHttp.OrderAsync(sell)).Fills.Single().BreakOutcome.ShouldBe(FillBreakOutcome.Reversed);
        (await UnsettledAsync(world)).ShouldBe(0m);
        var closure = await CustodialHttp.CloseAsync(world.TenantAdmin, world.AccountId);
        if (closure.StatusCode == HttpStatusCode.BadRequest)
        {
            (await CustodialHttp.ErrorsAsync(closure)).GetValueOrDefault("AccountId", []).ShouldNotContain("A broken trade on this account waits for a decision.");
        }

        // The bank reconciliation of a held break that a try reversed.
        var (reconciled, clientMoney) = await TradeSettlementReportsTests.WorldAsync("East Advisory", "east-advisory");
        var id = await HeldAsync(reconciled);
        (Items(await RunAndGetAsync(reconciled.TenantAdmin, clientMoney.PublicId))).ShouldContain(item => item.Kind == "TradesNeedingAction");
        await PeriodCloseHttp.ReopenAsync(reconciled.TenantAdmin, "2026-03-29", "Broken trade of 30 March");
        (await RetryAsync(reconciled.TenantAdmin, id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Items(await RunAndGetAsync(reconciled.TenantAdmin, clientMoney.PublicId)).ShouldNotContain(item => item.Kind == "TradesNeedingAction");
    }

    [Test]
    public async Task Example3_WithAStoredDayOfAnExternalAccount_TheReopeningIsRefused_AndTheTryAnswersStillClosed()
    {
        var world = await OrderWorld.CreateAsync();
        var external = await AccountHttp.OpenAccountAsync(world.TenantAdmin, world.Customer.PublicId, "Held elsewhere", "Brokerage", "USD");
        await ValuationHttp.PostAsync(world.TenantAdmin, ValuationHttp.Cash(external, "TransferIn", 100.00m, "2026-03-02T01:00:00Z"));
        var id = await HeldAsync(world);
        await ValuationRunDb.RunAsync(world.Tenant.Id, new DateOnly(2026, 4, 8));
        (await ValuationRunDb.ValuedThroughAsync(external)).ShouldBe(new DateOnly(2026, 3, 31));

        var reopen = await PeriodCloseHttp.ChangeAsync(world.TenantAdmin, new { closedThrough = "2026-03-29", note = "Broken trade of 30 March" });
        reopen.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await CustodialHttp.ErrorsAsync(await RetryAsync(world.TenantAdmin, id)))["Status"].ShouldBe([StillClosed]);
        (await OrderHttp.OrderAsync(id)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.PeriodClosed);
    }

    /// <summary>
    /// Example 1: a buy of 10 filled by 4 at 100.12, its Transaction moved to 30 March, the Tenant closed through 31
    /// March, then the broker breaks the fill: held with <c>PeriodClosed</c>.
    /// </summary>
    private static async Task<Guid> HeldAsync(OrderWorld world)
    {
        var (id, fill) = await BrokenTradeTests.FilledAsync(world, 4m);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(id), March30);
        if (await PeriodCloseHttp.ClosedThroughAsync(world.TenantAdmin, world.Tenant.Code) != "2026-03-31")
        {
            await PeriodCloseHttp.CloseAsync(world.TenantAdmin, "2026-03-31");
        }

        Feed.AddBroken(id, fill);
        await BrokerHttp.RunReportsAsync();
        (await OrderHttp.OrderAsync(id)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.PeriodClosed);
        return id;
    }

    /// <summary>A sell of 10 of 40 typed-in shares at 99.00 booked in the closed period, its proceeds spent on a buy,
    /// then broken: held with <c>PeriodClosed</c>.</summary>
    private static async Task<(OrderWorld World, Guid Sell)> SpentClosedSaleAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var world = await OrderWorld.CreateAsync(name, code, funding: 1000m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, world.InstrumentId, 40m);
        var (sell, sold) = await BrokenTradeDecisionTests.FillAsync(world, "Sell", 10m, 99m);
        await ValuationHttp.SetBookedAtAsync(await BrokenTradeDecisionTests.TransactionOfAsync(sell), March30);
        var beta = await OrderHttp.CreateInstrumentAsync(world.TenantAdmin, "BETA", "USD", 100m);
        var buy = await world.PlaceAsync("Buy", 9m, instrumentId: beta);
        await BrokerHttp.SendAsync();
        Feed.AddFill(buy, 9m, 100m);
        await BrokerHttp.RunReportsAsync();
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin, "2026-03-31");
        Feed.AddBroken(sell, sold);
        await BrokerHttp.RunReportsAsync();
        (await OrderHttp.OrderAsync(sell)).Fills.Single().BreakHoldReason.ShouldBe(FillBreakHoldReason.PeriodClosed);
        return (world, sell);
    }

    /// <summary>A sell of 10 of 40 typed-in shares at 99.00 in the open period, its proceeds spent on a buy, then
    /// broken: held by the flow with <c>InsufficientCash</c>.</summary>
    private static async Task<(OrderWorld World, Guid Sell)> SpentOpenSaleAsync()
    {
        var world = await OrderWorld.CreateAsync("South Advisory", "south-advisory", funding: 1000m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, world.InstrumentId, 40m);
        var (sell, sold) = await BrokenTradeDecisionTests.FillAsync(world, "Sell", 10m, 99m);
        var beta = await OrderHttp.CreateInstrumentAsync(world.TenantAdmin, "BETA", "USD", 100m);
        var buy = await world.PlaceAsync("Buy", 9m, instrumentId: beta);
        await BrokerHttp.SendAsync();
        Feed.AddFill(buy, 9m, 100m);
        await BrokerHttp.RunReportsAsync();
        Feed.AddBroken(sell, sold);
        await BrokerHttp.RunReportsAsync();
        return (world, sell);
    }

    private static string Path(Order order) => $"/orders/{order.PublicId}/fills/{order.Fills.Single().PublicId}/retry-break";

    private static async Task<HttpResponseMessage> RetryAsync(string accessToken, Guid orderId)
    {
        var order = await OrderHttp.OrderAsync(orderId);
        return await TenantHttp.Send(
            HttpMethod.Post, Path(order), accessToken, new { rowVersion = Convert.ToBase64String(order.RowVersion) });
    }

    private static async Task<HttpResponseMessage> ResolveAsync(string accessToken, Guid orderId)
    {
        var order = await OrderHttp.OrderAsync(orderId);
        return await TenantHttp.Send(
            HttpMethod.Post, $"/orders/{order.PublicId}/fills/{order.Fills.Single().PublicId}/resolve-break", accessToken,
            new { rowVersion = Convert.ToBase64String(order.RowVersion), note = "Corrected with an adjustment" });
    }

    private static async Task<List<Transaction>> ReversalsAsync(OrderWorld world)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == world.Tenant.Id && row.Type == TransactionType.Reversal)
            .OrderBy(row => row.Id)
            .ToListAsync();
    }

    /// <summary>The id of the person whose identity created a row, or null for the platform.</summary>
    private static async Task<int?> PersonOfAsync(string? createdBy)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.IdentityUserId == createdBy)
            .Select(row => (int?)row.Id)
            .SingleOrDefaultAsync();
    }

    private static async Task<decimal> UnsettledAsync(OrderWorld world)
    {
        var response = await AccountHttp.Send(HttpMethod.Get, $"/accounts/{world.AccountId}", world.TenantAdmin);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("unsettledCash").GetDecimal();
    }
}
