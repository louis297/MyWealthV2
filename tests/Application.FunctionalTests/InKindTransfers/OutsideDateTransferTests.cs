using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.InKindTransfers;

/// <summary>
/// Outside-date booking R11, R22–R24, R36 (example 3): a transfer in whose custody movement is processed after its
/// settlement date is booked at the last instant of that date, before a sale already booked, and the ledger replay of
/// its holding restates that sale, with a record of the cause <c>Entry</c> and no person.
/// </summary>
[Parallelizable]
public class OutsideDateTransferTests : TestBase
{
    private static readonly DateOnly Today = LedgerDay.Of(DateTimeOffset.UtcNow);
    private static DateOnly Yesterday => Today.AddDays(-1);

    private static async Task<Guid> PublicIdAsync(int transactionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Id == transactionId).Select(row => row.PublicId).SingleAsync();
    }

    [Test]
    public async Task Example3_ATransferInBeforeASale_RestatesTheSale_WithARecordOfTheEntry()
    {
        // F1: 100 at 10.00, five days ago, when the account was opened.
        var world = await TransferWorld.CreateAsync(holding: 0m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, world.InstrumentId, 100m, price: 10m);
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));

        // F2: a sale of 40 at 15.00, booked now.
        var sellId = await world.Orders.PlaceAsync("Sell", 40m);
        await BrokerHttp.SendAsync();
        BrokerHttp.Feed.AddFill(sellId, 40m, 15m);
        await BrokerHttp.RunReportsAsync();
        var f2 = await PublicIdAsync((await OrderHttp.OrderAsync(sellId)).Fills.Single().TransactionId!.Value);
        (await LedgerReplayHttp.LegCostAsync(f2)).ShouldBe(-400m);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((60m, 600m));

        // T1: a transfer in of 100 with cost 1,600, settled yesterday, processed now.
        var body = world.Body("In", 100m);
        body["cost"] = 1600m;
        var transferId = await TransferHttp.RequestAsync(world.Adviser, body);
        (await TransferHttp.ActAsync(world.TenantAdmin, transferId, "approve")).IsSuccessStatusCode.ShouldBeTrue();
        await TransferHttp.SendAsync();
        world.AddConfirmation(transferId, settlementDate: Yesterday);

        await TransferHttp.PullAndProcessAsync();

        var transfer = await TransferHttp.TransferAsync(transferId);
        transfer.Status.ShouldBe(InKindTransferStatus.Completed);
        var t1 = await PublicIdAsync(transfer.TransactionId!.Value);
        var item = await TransferHttp.TransactionAsync(world.TenantAdmin, t1);
        item.GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(LedgerDay.Last(Yesterday));
        item.GetProperty("ledgerReplay").GetProperty("restatedLegs").GetInt32().ShouldBe(1);
        transfer.CompletedAt!.Value.ShouldBeGreaterThan(LedgerDay.Last(Yesterday));

        (await LedgerReplayHttp.LegCostAsync(f2)).ShouldBe(-520m);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((160m, 2080m));

        var record = LedgerReplayHttp.Items(await LedgerReplayHttp.ListAsync(world.Tenant.PublicId)).ShouldHaveSingleItem();
        record.GetProperty("cause").GetString().ShouldBe("Entry");
        record.GetProperty("causeTransactionId").GetGuid().ShouldBe(t1);
        record.GetProperty("ranBy").ValueKind.ShouldBe(JsonValueKind.Null);
        record.GetProperty("restatedLegs").GetInt32().ShouldBe(1);
        record.GetProperty("costBefore").GetDecimal().ShouldBe(2200m);
        record.GetProperty("costAfter").GetDecimal().ShouldBe(2080m);

        var check = await LedgerCheckHttp.ReadAsync(world.Tenant.PublicId);
        LedgerCheckHttp.HoldingRows(check).ShouldBeEmpty();
        LedgerCheckHttp.AccountRows(check).ShouldBeEmpty();
    }

    [Test]
    public async Task ATransferInSettledToday_IsBookedAtThePlatformTime_AndWritesNoRecord()
    {
        var world = await TransferWorld.CreateAsync(holding: 0m);
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));
        var transferId = await world.SentAsync("In", 100m);
        var before = DateTimeOffset.UtcNow;
        world.AddConfirmation(transferId);

        await TransferHttp.PullAndProcessAsync();

        var transfer = await TransferHttp.TransferAsync(transferId);
        var item = await TransferHttp.TransactionAsync(world.TenantAdmin, await PublicIdAsync(transfer.TransactionId!.Value));
        item.GetProperty("bookedAt").GetDateTimeOffset().ShouldBeGreaterThanOrEqualTo(before);
        (await LedgerReplayHttp.RecordCountAsync(world.Tenant.Id)).ShouldBe(0);
    }
}
