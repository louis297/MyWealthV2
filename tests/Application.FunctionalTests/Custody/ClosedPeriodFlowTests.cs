using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Custody;

/// <summary>Period-close R16, R23 (example 4): a flow of a Custodial account books at the platform time and is not
/// refused by a close, also when it takes back a deposit or a payout booked in the closed period. The tests move the
/// server's rows into March with a direct update, since the platform books them now.</summary>
[Parallelizable]
public class ClosedPeriodFlowTests : TestBase
{
    private static readonly DateTimeOffset March23 = new(2026, 3, 23, 1, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset March24 = new(2026, 3, 24, 1, 0, 0, TimeSpan.Zero);

    /// <summary>Outside-date booking R30 (example 5): a close date is at most the last final day, so a line valued
    /// yesterday is still booked yesterday with the close date on the last final day.</summary>
    [Test]
    public async Task WithTheCloseDateOnTheLastFinalDay_ALineValuedYesterday_IsBookedYesterday()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var lastFinalDay = PeriodCloseHttp.LastFinalDay();
        await Interest.InterestDb.BackdateAsync(world.AccountId, lastFinalDay.AddDays(-3));
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin.AccessToken, lastFinalDay.ToString("yyyy-MM-dd"));
        var yesterday = lastFinalDay.AddDays(1);

        var sent = BankFeedHttp.Feed.AddReceipt(
            world.ClientMoney.AccountNumber, 700m, "USD", world.DepositReference, valueDate: yesterday);
        await BankFeedHttp.RunAsync();

        var line = await BankFeedHttp.LineAsync(sent.Id!);
        (await BankFeedHttp.TransactionsOfLineAsync(line.PublicId)).ShouldHaveSingleItem().BookedAt
            .ShouldBe(LedgerDay.Last(yesterday));
    }

    [Test]
    public async Task Example4_TheRecallOfD2_PostsItsReversal_AndTheValuationOf31MarchStillCountsThe500()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var d1 = await world.ReceiveAsync(10_000m, world.DepositReference);
        var d2 = await world.ReceiveAsync(500m, world.DepositReference);
        await MoveDepositAsync(d1, March23);
        await MoveDepositAsync(d2, March24);
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin.AccessToken, "2026-03-31");

        AddRecall(world, d2.OutsideId, 500m);
        await BankFeedHttp.RunAsync();

        var written = await BankFeedHttp.TransactionsOfLineAsync(d2.PublicId);
        written.Select(row => row.Type).ShouldBe([TransactionType.TransferIn, TransactionType.Reversal]);
        written[1].BookedAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        (await BankFeedHttp.LineAsync(d2.OutsideId)).Status.ShouldBe(BankStatementLineStatus.Returned);
        (await world.CashBalanceAsync()).ShouldBe(10_000m);
        foreach (var day in new[] { new DateOnly(2026, 3, 24), new DateOnly(2026, 3, 31) })
        {
            (await ValuationHttp.ReadAsync(world.TenantAdmin.AccessToken, world.AccountId, day)).GetProperty("cash").GetDecimal()
                .ShouldBe(10_500m, day.ToString());
        }
    }

    [Test]
    public async Task Example4_ADepositMatchedAfterTheClose_IsPostedAtThePlatformTime()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin.AccessToken, "2026-03-31");

        var line = await world.ReceiveAsync(250m, world.DepositReference);

        var deposit = (await BankFeedHttp.TransactionsOfLineAsync(line.PublicId)).ShouldHaveSingleItem();
        deposit.Type.ShouldBe(TransactionType.TransferIn);
        (await world.CashBalanceAsync()).ShouldBe(250m);
    }

    [Test]
    public async Task TheUndoOfAMatch_OfADepositBookedInTheClosedPeriod_PostsItsReversal()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var line = await world.ReceiveAsync(80m, world.DepositReference);
        await MoveDepositAsync(line, March24);
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin.AccessToken, "2026-03-31");

        var response = await StatementLineHttp.ActAsync(world.TenantAdmin.AccessToken, line.PublicId, "unmatch", new()
        {
            ["note"] = "Wrong customer"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await BankFeedHttp.TransactionsOfLineAsync(line.PublicId)).Select(row => row.Type)
            .ShouldBe([TransactionType.TransferIn, TransactionType.Reversal]);
        (await world.CashBalanceAsync()).ShouldBe(0m);
    }

    [Test]
    public async Task AReturnedPayout_BookedInTheClosedPeriod_PostsItsReversal()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var (id, payoutLine) = await world.PaidAsync(300m);
        var payout = (await PayoutsAsync(id)).ShouldHaveSingleItem();
        await ValuationHttp.SetBookedAtAsync(payout.PublicId, March24);
        await PeriodCloseHttp.CloseAsync(world.TenantAdmin, "2026-03-31");
        world.AddReturnLine(payoutLine, 300m, "Account closed at the payee's bank");

        await BankFeedHttp.RunAsync();

        (await PayoutsAsync(id)).Select(row => row.Type).ShouldBe([TransactionType.TransferOut, TransactionType.Reversal]);
        (await world.CashAsync()).Cash.ShouldBe(1000m);
    }

    /// <summary>Moves the deposit a matched line posted to <paramref name="bookedAt"/>.</summary>
    private static async Task MoveDepositAsync(BankStatementLine line, DateTimeOffset bookedAt)
    {
        var deposit = (await BankFeedHttp.TransactionsOfLineAsync(line.PublicId)).ShouldHaveSingleItem();
        await ValuationHttp.SetBookedAtAsync(deposit.PublicId, bookedAt);
    }

    private static void AddRecall(DepositMatchingWorld world, string receiptId, decimal amount) =>
        BankFeedHttp.Feed.Add(world.ClientMoney.AccountNumber, new BankFeedLine(
            "recall-" + Guid.NewGuid().ToString("N"), DateOnly.FromDateTime(DateTime.UtcNow), BankLineDirection.Debit, amount,
            "USD", "J SMITH", "12-3456-7890042-00", null, ReturnOf: receiptId, ReturnReason: "Payer's bank recalled the payment"));

    private static async Task<List<Transaction>> PayoutsAsync(Guid withdrawalId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.SourceKind == TransactionSourceKind.Payment && row.SourcePublicId == withdrawalId)
            .OrderBy(row => row.Id)
            .ToListAsync();
    }
}
