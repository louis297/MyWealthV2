using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.BankFeed;

/// <summary>
/// Outside-date booking R16, R34 (example 2): a payout whose debit line is processed after its value date is booked at
/// the last instant of that date only when the balance of that day covers it. R37: the Reversal that takes back a
/// deposit or a payout keeps the platform time.
/// </summary>
[Parallelizable]
public class OutsideDatePayoutTests : TestBase
{
    private static readonly DateOnly Today = LedgerDay.Of(DateTimeOffset.UtcNow);
    private static DateOnly Yesterday => Today.AddDays(-1);

    /// <summary>A world whose account holds <paramref name="funding"/> since five days ago.</summary>
    private static async Task<WithdrawalWorld> FundedEarlierAsync(decimal funding)
    {
        var world = await WithdrawalWorld.CreateAsync(funding: funding);
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));
        return world;
    }

    private static async Task<Transaction> PayoutOfAsync(Guid withdrawalId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.SourceKind == TransactionSourceKind.Payment && row.SourcePublicId == withdrawalId);
    }

    private static async Task<Transaction> ReversalOfAsync(Guid transactionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var original = await db.Transactions.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == transactionId);
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == original.ReversedByTransactionId);
    }

    private static async Task<string> StatusAsync(WithdrawalWorld world, Guid withdrawalId) =>
        (await WithdrawalHttp.GetAsync(world.TenantAdmin, withdrawalId)).GetProperty("status").GetString()!;

    [Test]
    public async Task Example2_K2_ThePayoutIsBookedAtTheLastInstantOfItsValueDate()
    {
        var world = await FundedEarlierAsync(500.00m);

        var (withdrawal, _) = await world.PaidAsync(400.00m, Yesterday);

        (await PayoutOfAsync(withdrawal)).BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        (await StatusAsync(world, withdrawal)).ShouldBe("Paid");
        (await world.CashAsync()).Cash.ShouldBe(100.00m);
    }

    [Test]
    public async Task Example2_K3_APayoutThatYesterdaysBalanceDoesNotCover_IsBookedAtThePlatformTime()
    {
        var world = await FundedEarlierAsync(100.00m);
        (await CustodialHttp.FundAsync(world.TenantAdmin, world.AccountId, 300.00m)).IsSuccessStatusCode.ShouldBeTrue();
        var before = DateTimeOffset.UtcNow;

        var (withdrawal, _) = await world.PaidAsync(400.00m, Yesterday);

        (await PayoutOfAsync(withdrawal)).BookedAt.ShouldBeGreaterThanOrEqualTo(before);
        (await StatusAsync(world, withdrawal)).ShouldBe("Paid");
        (await world.CashAsync()).Cash.ShouldBe(0m);
    }

    [Test]
    public async Task AReturnedPayout_PostsItsReversalAtThePlatformTime()
    {
        var world = await FundedEarlierAsync(500.00m);
        var (withdrawal, payoutLine) = await world.PaidAsync(400.00m, Yesterday);
        var payout = await PayoutOfAsync(withdrawal);
        payout.BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        var before = DateTimeOffset.UtcNow;

        world.AddReturnLine(payoutLine, 400.00m, valueDate: Yesterday);
        await BankFeedHttp.RunAsync();

        (await ReversalOfAsync(payout.PublicId)).BookedAt.ShouldBeGreaterThanOrEqualTo(before);
    }

    [Test]
    public async Task ARecalledDeposit_PostsItsReversalAtThePlatformTime()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));
        var receipt = BankFeedHttp.Feed.AddReceipt(
            world.ClientMoney.AccountNumber, 500.00m, "USD", world.DepositReference, valueDate: Yesterday);
        await BankFeedHttp.RunAsync();
        var line = await BankFeedHttp.LineAsync(receipt.Id!);
        var deposit = (await BankFeedHttp.TransactionsOfLineAsync(line.PublicId)).First(row => row.Type == TransactionType.TransferIn);
        deposit.BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        var before = DateTimeOffset.UtcNow;

        BankFeedHttp.Feed.Add(world.ClientMoney.AccountNumber, new BankFeedLine(
            "recall-" + Guid.NewGuid().ToString("N"), Yesterday, BankLineDirection.Debit, 500.00m, "USD", "J SMITH",
            "12-3456-7890042-00", null, ReturnOf: receipt.Id, ReturnReason: "Payer's bank recalled the payment"));
        await BankFeedHttp.RunAsync();

        (await ReversalOfAsync(deposit.PublicId)).BookedAt.ShouldBeGreaterThanOrEqualTo(before);
    }
}
