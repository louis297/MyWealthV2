using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.FunctionalTests.BankFeed;

/// <summary>
/// Outside-date booking R11, R33 (example 1): the deposit of a receipt processed after its value date is booked at the
/// last instant of that date while it is an open day of the Account. Each test reads the clock once, at its start.
/// </summary>
[Parallelizable]
public class OutsideDateDepositTests : TestBase
{
    private static readonly DateOnly Today = LedgerDay.Of(DateTimeOffset.UtcNow);
    private static DateOnly Yesterday => Today.AddDays(-1);

    /// <summary>A world whose account was opened five days ago, so that yesterday is an open day (R6).</summary>
    private static async Task<DepositMatchingWorld> OpenedEarlierAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await DepositMatchingWorld.CreateAsync(name, code);
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));
        return world;
    }

    private static async Task<BankStatementLine> ReceiveAsync(
        DepositMatchingWorld world,
        decimal amount,
        DateOnly valueDate,
        string? reference = null)
    {
        var sent = BankFeedHttp.Feed.AddReceipt(
            world.ClientMoney.AccountNumber, amount, world.ClientMoney.Currency, reference, valueDate: valueDate);
        await BankFeedHttp.RunAsync();
        return await BankFeedHttp.LineAsync(sent.Id!);
    }

    private static async Task<Transaction> DepositOfAsync(BankStatementLine line) =>
        (await BankFeedHttp.TransactionsOfLineAsync(line.PublicId)).ShouldHaveSingleItem();

    [Test]
    public async Task ALineValuedYesterday_MatchedByReference_IsBookedAtTheLastInstantOfYesterday()
    {
        var world = await OpenedEarlierAsync();
        var before = DateTimeOffset.UtcNow;

        var line = await ReceiveAsync(world, 10000.00m, Yesterday, world.DepositReference);

        line.Status.ShouldBe(BankStatementLineStatus.Matched);
        var deposit = await DepositOfAsync(line);
        deposit.BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        line.MatchedAt!.Value.ShouldBeGreaterThanOrEqualTo(before);

        using var item = await CustodialHttp.GetTransactionAsync(world.TenantAdmin.AccessToken, deposit.PublicId);
        var root = item.RootElement;
        root.GetProperty("type").GetString().ShouldBe("TransferIn");
        root.GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(LedgerDay.Last(Yesterday));
        root.GetProperty("bookedAt").GetString()!.ShouldEndWith("23:59:59.9999999Z");
        root.GetProperty("bankReceipt").GetProperty("valueDate").GetString().ShouldBe(Yesterday.ToString("yyyy-MM-dd"));
    }

    [Test]
    public async Task ALineValuedYesterday_MatchedByHand_IsBookedAtTheLastInstantOfYesterday()
    {
        var world = await OpenedEarlierAsync();
        var line = await ReceiveAsync(world, 250.00m, Yesterday);
        line.Status.ShouldBe(BankStatementLineStatus.Unmatched);

        var response = await StatementLineHttp.ActAsync(
            world.TenantAdmin.AccessToken, line.PublicId, "match", new() { ["accountId"] = world.AccountId });

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await DepositOfAsync(line)).BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(-3)]
    public async Task ALineValuedTodayTomorrowOrThreeDaysAgo_IsBookedAtThePlatformTime(int days)
    {
        var world = await OpenedEarlierAsync();
        var before = DateTimeOffset.UtcNow;

        var line = await ReceiveAsync(world, 100.00m, Today.AddDays(days), world.DepositReference);

        var deposit = await DepositOfAsync(line);
        deposit.BookedAt.ShouldBeGreaterThanOrEqualTo(before);
        deposit.BookedAt.ShouldBe(line.MatchedAt!.Value);
    }

    [Test]
    public async Task AnAccountOpenedToday_BooksALineValuedYesterday_AtThePlatformTime()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var before = DateTimeOffset.UtcNow;

        var line = await ReceiveAsync(world, 100.00m, Yesterday, world.DepositReference);

        (await DepositOfAsync(line)).BookedAt.ShouldBeGreaterThanOrEqualTo(before);
    }

    [Test]
    public async Task TheValuationOfYesterday_CountsTheDeposit()
    {
        var world = await OpenedEarlierAsync();

        await ReceiveAsync(world, 10000.00m, Yesterday, world.DepositReference);

        var valuation = await ValuationHttp.ReadAsync(world.TenantAdmin.AccessToken, world.AccountId, Yesterday);
        valuation.GetProperty("cash").GetDecimal().ShouldBe(10000.00m);
    }

    /// <summary>Example 1 and example 5: the accrual of Monday counts the late deposit; after a manual run through
    /// yesterday the next line of yesterday is booked at the platform time and the accrual stays.</summary>
    [Test]
    public async Task Example1_TheAccrualOfTheDayCountsTheLateDeposit_AndARunThroughYesterdayClosesIt()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await InterestDb.InsertScheduleAsync(world.Tenant.Id, "USD", Today.AddDays(-30), 3.65m);
        await ReceiveAsync(world, 2000.00m, Today, world.DepositReference);
        await InterestDb.BackdateAsync(world.AccountId, Today.AddDays(-5));

        var late = await ReceiveAsync(world, 10000.00m, Yesterday, world.DepositReference);
        (await DepositOfAsync(late)).BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        await InterestDb.RunAsync(world.Tenant.Id, Yesterday);

        var rows = await InterestDb.RowsAsync(world.AccountId);
        rows.Single(row => row.Date == Yesterday).Amount.ShouldBe(1.20m);
        rows.Single(row => row.Date == Yesterday.AddDays(-1)).Amount.ShouldBe(0.20m);

        var before = DateTimeOffset.UtcNow;
        var after = await ReceiveAsync(world, 500.00m, Yesterday, world.DepositReference);
        (await DepositOfAsync(after)).BookedAt.ShouldBeGreaterThanOrEqualTo(before);
        (await InterestDb.RowsAsync(world.AccountId)).Single(row => row.Date == Yesterday).Amount.ShouldBe(1.20m);
    }

    [Test]
    public async Task TwoTenants_ALateLineOfOneTenant_ChangesNothingOfTheOther()
    {
        var north = await OpenedEarlierAsync();
        var south = await OpenedEarlierAsync("South Advisory", "south-advisory");

        var line = await ReceiveAsync(north, 300.00m, Yesterday, north.DepositReference);

        (await DepositOfAsync(line)).BookedAt.ShouldBe(LedgerDay.Last(Yesterday));
        (await south.CashBalanceAsync()).ShouldBe(0m);
        (await CustodialHttp.TransactionCountAsync(south.AccountId)).ShouldBe(0);
        var valuation = await ValuationHttp.ReadAsync(south.TenantAdmin.AccessToken, south.AccountId, Yesterday);
        valuation.GetProperty("cash").GetDecimal().ShouldBe(0m);
    }
}
