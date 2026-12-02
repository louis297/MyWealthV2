using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-collection R8–R13, R23: the collect step of one account and the run, on §1.1.</summary>
[Parallelizable]
public class AdvisoryFeeCollectionTests : TestBase
{
    /// <summary>§1.1 A: 400.00 of April's 595.89 is taken; the rest waits for the deposit, and the next run takes it;
    /// May is taken in full when it is billed.</summary>
    [Test]
    public async Task A_TakesWhatTheCashAllows_ThenTheRestAfterADeposit_ThenMay()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, account, 400.00m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        await StoreAsync(account, On(4, 1), On(5, 1), 800_000m);
        await StoreAsync(account, On(5, 2), On(5, 4), 799_600m);
        await StoreAsync(account, On(5, 5), On(5, 5), 800_600m);
        await StoreAsync(account, On(5, 6), On(5, 31), 800_404.11m);

        // Sun 2 May 13:30, through Fri 30 April.
        await SetValuedThroughAsync(account, On(4, 30));
        var sunday = await AccrueAsync(account, On(4, 30));
        (sunday.ChargesCreated, sunday.CollectionsPosted).ShouldBe((1, 1));
        var a1 = (await ChargesAsync(account)).ShouldHaveSingleItem();
        (a1.Amount, a1.CollectedAmount, a1.Unpaid).ShouldBe((595.89m, 400.00m, 195.89m));
        (await CashAsync(account)).ShouldBe(0m);
        var first = (await FeesAsync(account)).ShouldHaveSingleItem();
        first.ShouldSatisfyAllConditions(
            fee => fee.Amount.ShouldBe(-400.00m),
            fee => fee.Role.ShouldBe(CashLegRole.Fee),
            fee => fee.Kind.ShouldBe(FeeKind.Advisory),
            fee => fee.ChargeId.ShouldBe(a1.Id),
            fee => fee.BasisAmount.ShouldBe(800_000m),
            fee => fee.FeeAmount.ShouldBe(400.00m),
            fee => fee.SourceKind.ShouldBe(TransactionSourceKind.AdvisoryFeeRun),
            fee => fee.SourceId.ShouldNotBeNull(),
            fee => fee.Memo.ShouldBe("Advisory fee"),
            fee => fee.CreatedBy.ShouldBe("system"));

        // Mon 3 and Tue 4 May: no cash, nothing is posted.
        await SetValuedThroughAsync(account, On(5, 2));
        (await AccrueAsync(account, On(5, 2))).CollectionsPosted.ShouldBe(0);

        // Wed 5 May 15:00: a deposit of 1,000.00. Thu 6 May 13:30: the run takes the rest of April, accruing nothing new.
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, account, 1_000.00m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        var thursday = await AccrueAsync(account, On(5, 2));
        (thursday.HadDays, thursday.ChargesCreated, thursday.CollectionsPosted).ShouldBe((false, 0, 1));
        (await ChargesAsync(account)).Single().Unpaid.ShouldBe(0m);
        (await FeesAsync(account)).Select(fee => fee.Amount).ShouldBe([-400.00m, -195.89m]);
        (await CashAsync(account)).ShouldBe(804.11m);

        // Wed 2 June 13:30, through Mon 31 May: May in full.
        await SetValuedThroughAsync(account, On(5, 31));
        var june = await AccrueAsync(account, On(5, 31));
        (june.ChargesCreated, june.CollectionsPosted).ShouldBe((1, 1));
        var a2 = (await ChargesAsync(account))[1];
        (a2.Amount, a2.CollectedAmount).ShouldBe((615.96m, 615.96m));
        (await FeesAsync(account)).Select(fee => (fee.Amount, fee.ChargeId))
            .ShouldBe([(-400.00m, (int?)a1.Id), (-195.89m, (int?)a1.Id), (-615.96m, (int?)a2.Id)]);
        (await CashAsync(account)).ShouldBe(188.15m);
    }

    /// <summary>§1.1 B: the 900.00 reserved for a withdrawal is not taken, and its payout is posted after.</summary>
    [Test]
    public async Task B_ReservedCashIsNotTaken_AndThePayoutIsStillPosted()
    {
        var world = await WithdrawalWorld.CreateAsync();
        await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 200_000m);
        var withdrawal = await world.RequestAsync(900.00m);

        (await AccrueAsync(world.AccountId, On(4, 30))).CollectionsPosted.ShouldBe(1);

        var b1 = (await ChargesAsync(world.AccountId)).ShouldHaveSingleItem();
        (b1.AccruedAmount, b1.Amount, b1.CollectedAmount, b1.Unpaid).ShouldBe((164.38356150m, 164.38m, 100.00m, 64.38m));
        (await CashAsync(world.AccountId)).ShouldBe(900.00m);

        // Mon 3 May: the payout of the withdrawal is posted; the 900.00 was reserved.
        (await WithdrawalHttp.ActAsync(world.TenantAdmin, withdrawal, "approve")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await BankFeedHttp.SendAsync();
        world.AddPayoutLine(withdrawal, 900.00m);
        await BankFeedHttp.RunAsync();
        (await CashAsync(world.AccountId)).ShouldBe(0m);
    }

    /// <summary>R9: two unpaid charges are paid the oldest first, as two Transactions of one run.</summary>
    [Test]
    public async Task TwoUnpaidCharges_ArePaidTheOldestFirst_AsTwoTransactionsOfOneRun()
    {
        var world = await CollectionWorld.CreateAsync();
        var account = await world.OpenAsync();
        await ValueAsync(account, On(4, 1), On(5, 31), 100_000m);
        (await AccrueAsync(account, On(4, 30))).ChargesCreated.ShouldBe(1);
        (await AccrueAsync(account, On(5, 31))).ChargesCreated.ShouldBe(1);
        var unpaid = await ChargesAsync(account);
        unpaid.Select(charge => (charge.Amount, charge.Unpaid)).ShouldBe([(82.19m, 82.19m), (84.93m, 84.93m)]);

        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, account, 100.00m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        var run = await RunAsync(world.TenantId, On(5, 31));

        (run.ChargesCreated, run.CollectionsPosted).ShouldBe((0, 2));
        var charges = await ChargesAsync(account);
        charges.Select(charge => charge.CollectedAmount).ShouldBe([82.19m, 17.81m]);
        (await FeesAsync(account)).Select(fee => (fee.Amount, fee.ChargeId, fee.SourceId))
            .ShouldBe([(-82.19m, (int?)charges[0].Id, (Guid?)run.PublicId), (-17.81m, (int?)charges[1].Id, (Guid?)run.PublicId)]);
        (await CashAsync(account)).ShouldBe(0m);
    }

    /// <summary>R8: the proceeds of a sale that has not settled are taken.</summary>
    [Test]
    public async Task TheProceedsOfASaleThatHasNotSettled_AreTaken()
    {
        var world = await OrderWorld.CreateAsync(funding: 1_000.00m);
        await InsertScheduleAsync(world.People.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 200_000m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, world.InstrumentId, 40m);
        var id = await world.PlaceAsync("Sell", 10m);
        await BrokerHttp.SendAsync();
        BrokerHttp.Feed.AddFill(id, 10m, 99m);
        await BrokerHttp.RunReportsAsync();
        (await CashAsync(world.AccountId)).ShouldBe(985.00m);

        (await AccrueAsync(world.AccountId, On(4, 30))).CollectionsPosted.ShouldBe(1);

        (await ChargesAsync(world.AccountId)).Single().CollectedAmount.ShouldBe(164.38m);
        (await CashAsync(world.AccountId)).ShouldBe(820.62m);
    }

    /// <summary>R21 and advisory-fee-accrual R18: a closing account is not billed and nothing is collected from it;
    /// after the closure is cancelled the next run takes it up.</summary>
    [Test]
    public async Task AClosingAccount_IsNeitherBilledNorCollected_AndIsTakenUpAfterACancel()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var tenantId = world.Tenant.Id;
        await InsertScheduleAsync(tenantId, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await StoreAsync(world.AccountId, On(4, 1), On(4, 30), 200_000m);

        // The closure is requested before April is valued, so its own fee step (advisory-fee-at-closure R3) has nothing
        // to accrue; April is valued while the account is closing.
        var closure = await AccountClosureHttp.RequestAsync(world.Adviser, world.AccountId, world.NominatedBankAccountId);
        await SetValuedThroughAsync(world.AccountId, On(4, 30));
        var whileClosing = await RunAsync(tenantId, On(4, 30));
        (whileClosing.ChargesCreated, whileClosing.CollectionsPosted).ShouldBe((0, 0));
        (await ChargesAsync(world.AccountId)).ShouldBeEmpty();

        var withdrawal = await AccountClosureHttp.WithdrawalIdAsync(world.TenantAdmin, world.AccountId, closure);
        (await WithdrawalHttp.ActAsync(world.Adviser, withdrawal, "cancel")).IsSuccessStatusCode.ShouldBeTrue();
        var after = await RunAsync(tenantId, On(4, 30));

        (after.ChargesCreated, after.CollectionsPosted).ShouldBe((1, 1));
        (await CashAsync(world.AccountId)).ShouldBe(1_000.00m - 164.38m);
    }

    /// <summary>R23: a failure in the collect step rolls back that account's accrual and charge only; the next run
    /// does all three again.</summary>
    [Test]
    public async Task AFailureInTheCollectStep_RollsBackThatAccountOnly()
    {
        var world = await CollectionWorld.CreateAsync();
        var failing = await world.OpenAsync();
        var other = await world.OpenAsync();
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, failing, 50.00m)).StatusCode
            .ShouldBe(HttpStatusCode.Created);
        await ValueAsync(failing, On(4, 1), On(4, 30), 100_000m);
        await ValueAsync(other, On(4, 1), On(4, 30), 100_000m);

        await ExecuteAsync("""
            CREATE TRIGGER [TR_Test_FailAdvisoryFeeDetail] ON [TransactionFeeDetails] AFTER INSERT AS
            IF EXISTS (SELECT 1 FROM inserted WHERE [Kind] = 1) THROW 50000, N'The collect step fails in this test.', 1;
            """);
        try
        {
            var failed = await RunAsync(world.TenantId, On(4, 30));

            (failed.AccountsProcessed, failed.AccountsFailed, failed.DaysAccrued).ShouldBe((2, 1, 30));
            (failed.ChargesCreated, failed.CollectionsPosted).ShouldBe((1, 0));
            (await RowsAsync(failing)).ShouldBeEmpty();
            (await ChargesAsync(failing)).ShouldBeEmpty();
            (await AccruedThroughAsync(failing)).ShouldBeNull();
            (await ChargesAsync(other)).ShouldHaveSingleItem().Unpaid.ShouldBe(82.19m);
        }
        finally
        {
            await ExecuteAsync("DROP TRIGGER [TR_Test_FailAdvisoryFeeDetail];");
        }

        var next = await RunAsync(world.TenantId, On(4, 30));

        (next.AccountsProcessed, next.AccountsFailed, next.ChargesCreated, next.CollectionsPosted).ShouldBe((1, 0, 1, 1));
        (await ChargesAsync(failing)).Single().CollectedAmount.ShouldBe(50.00m);
    }

    /// <summary>R23: the stored run of §1.1's Sunday 2 May for accounts A, B and D: three accounts accrued, two charges
    /// and two collections.</summary>
    [Test]
    public async Task TheStoredRun_CountsItsChargesAndItsCollections()
    {
        var world = await CollectionWorld.CreateAsync();
        var a = await world.OpenAsync();
        var b = await world.OpenAsync();
        var d = await world.OpenAsync();
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, a, 400.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CustodialHttp.FundAsync(world.Nominated.TenantAdmin.AccessToken, b, 1_000.00m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await ValueAsync(a, On(4, 1), On(4, 30), 800_000m);
        await ValueAsync(b, On(4, 1), On(4, 30), 200_000m);
        await ValueAsync(d, On(4, 1), On(4, 30), 1m);

        var run = await RunAsync(world.TenantId, On(4, 30));

        (run.AccountsProcessed, run.DaysAccrued, run.ChargesCreated, run.CollectionsPosted).ShouldBe((3, 90, 2, 2));
    }

    private static async Task ExecuteAsync(string sql)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync(sql);
    }
}
