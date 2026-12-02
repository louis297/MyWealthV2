using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AccountClosures.ClosureFeeWorld;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AccountClosures;

/// <summary>Advisory-fee-at-closure R2–R6, R8, R10, R12, R13: the request of a closure accrues the Account through its
/// <c>valuedThrough</c>, bills every row not billed yet as one charge, collects every unpaid charge, and works out the
/// payout from the cash that is left; §1.1 G, K and L.</summary>
[Parallelizable]
public class AdvisoryFeeAtClosureTests : TestBase
{
    /// <summary>§1.1 G: April billed and collected by the daily run; May accrued through Monday 17 May.</summary>
    private static async Task<Withdrawals.WithdrawalWorld> GAsync()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 200_000m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(5, 1), 200_000m);
        await StoreAsync(account, On(5, 2), On(5, 18), 199_835.62m);
        await SetValuedThroughAsync(account, On(4, 30));
        (await AccrueAsync(account, On(4, 30))).CollectionsPosted.ShouldBe(1);
        await SetValuedThroughAsync(account, On(5, 17));
        (await AccrueAsync(account, On(5, 17))).ChargesCreated.ShouldBe(0);
        (await CashAsync(account)).ShouldBe(199_835.62m);
        return world;
    }

    [Test]
    public async Task G_TheFeeIsAccruedBilledAndCollected_BeforeThePayout()
    {
        var world = await GAsync();
        var account = world.AccountId;
        await SetValuedThroughAsync(account, On(5, 18));

        var closureId = await CloseAsync(world);

        // R3: the day of 18 May is stored and not accrued yet; the request accrues it, and no day after it.
        (await RowsAsync(account)).Last().ShouldSatisfyAllConditions(
            row => row.Date.ShouldBe(On(5, 18)),
            row => row.Amount.ShouldBe(5.47494849m));
        (await AccruedThroughAsync(account)).ShouldBe(On(5, 18));

        // R4: every row not billed, whatever its month, as one charge.
        var charges = await ChargesAsync(account);
        charges.Count.ShouldBe(2);
        var g2 = charges[1];
        g2.ShouldSatisfyAllConditions(
            charge => (charge.PeriodFrom, charge.PeriodTo, charge.Days).ShouldBe((On(5, 1), On(5, 18), 18)),
            charge => charge.AccruedAmount.ShouldBe(98.55357638m),
            charge => charge.Amount.ShouldBe(98.55m),
            charge => charge.AverageValue.ShouldBe(199_844.7522m),
            charge => charge.CollectedAmount.ShouldBe(98.55m));
        (await RowsAsync(account)).Where(row => row.Date >= On(5, 1)).ShouldAllBe(row => row.AdvisoryFeeChargeId == g2.Id);

        // R6: the run of the fee step, for the Account and the requester.
        var accountInternalId = await AccountInternalIdAsync(account);
        var run = (await ClosureRunsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        run.ShouldSatisfyAllConditions(
            item => item.AccountId.ShouldBe(accountInternalId),
            item => item.RanByUserId.ShouldBe(world.People.Adviser.Id),
            item => item.ThroughDate.ShouldBe(ValuationRunDb.LastFinalDay),
            item => item.CompletedAt.ShouldNotBeNull(),
            item => (item.AccountsProcessed, item.AccountsFailed, item.DaysAccrued, item.DaysIncomplete).ShouldBe((1, 0, 1, 0)),
            item => (item.ChargesCreated, item.CollectionsPosted).ShouldBe((1, 1)));
        g2.AdvisoryFeeRunId.ShouldBe(run.Id);

        // R5: one Fee Transaction from the run, by the requester.
        var fee = (await FeesAsync(account)).Last();
        fee.ShouldSatisfyAllConditions(
            item => item.Amount.ShouldBe(-98.55m),
            item => item.ChargeId.ShouldBe(g2.Id),
            item => item.SourceKind.ShouldBe(TransactionSourceKind.AdvisoryFeeRun),
            item => item.SourceId.ShouldBe(run.PublicId),
            item => item.CreatedBy.ShouldBe(world.People.Adviser.IdentityUserId));

        // R8: the payout is the cash after the fee.
        (await CashAsync(account)).ShouldBe(199_737.07m);
        (await AccountClosureHttp.WithdrawalsAsync(account)).ShouldHaveSingleItem().Amount.ShouldBe(199_737.07m);
        var closure = (await AccountClosureHttp.ClosuresAsync(account)).ShouldHaveSingleItem();
        closure.ShouldSatisfyAllConditions(
            item => item.PublicId.ShouldBe(closureId),
            item => item.Status.ShouldBe(AccountClosureStatus.InProgress),
            item => item.CashBalanceAtRequest.ShouldBe(199_737.07m),
            item => item.AdvisoryFeeCollected.ShouldBe(98.55m),
            item => item.AdvisoryFeeWaived.ShouldBe(0m),
            item => item.PayoutAmount.ShouldBe(199_737.07m));
    }

    /// <summary>R10, R12: the daily run skips a closing account; the completion takes no fee; after it no day up to the
    /// completion is accrued, also after a reopen.</summary>
    [Test]
    public async Task G_TheDailyRunSkipsIt_TheCompletionTakesNoFee_AndNoLaterDayIsCharged()
    {
        var world = await GAsync();
        var account = world.AccountId;
        await SetValuedThroughAsync(account, On(5, 18));
        var closureId = await CloseAsync(world);

        await StoreAsync(account, On(5, 19), On(5, 24), 199_737.07m);
        await SetValuedThroughAsync(account, On(5, 19));
        await RunAsync(world.Tenant.Id, On(5, 19));
        (await AccruedThroughAsync(account)).ShouldBe(On(5, 18));

        await AccountClosureHttp.PayOutAsync(world, closureId, 199_737.07m);

        (await AccountClosureHttp.ClosuresAsync(account)).Single().Status.ShouldBe(AccountClosureStatus.Completed);
        (await ChargesAsync(account)).Count.ShouldBe(2);
        (await FeesAsync(account)).Count.ShouldBe(2);
        (await ClosureRunsAsync(world.Tenant.Id)).Count.ShouldBe(1);
        (await CashAsync(account)).ShouldBe(0m);

        await AccountClosureHttp.ReopenAsync(world.TenantAdmin, account);
        await SetValuedThroughAsync(account, On(5, 24));
        await AccrueAsync(account, On(5, 24));
        (await RowsAsync(account)).Max(row => row.Date).ShouldBe(On(5, 18));
    }

    /// <summary>R5: an older unpaid charge and the charge of the closure are collected the oldest first, as two
    /// Transactions of one run.</summary>
    [Test]
    public async Task AnOlderUnpaidCharge_AndTheChargeOfTheClosure_AreCollectedTheOldestFirst()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 400m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(5, 18), 800_000m);
        await SetValuedThroughAsync(account, On(4, 30));
        await AccrueAsync(account, On(4, 30));
        (await ChargesAsync(account)).Single().Unpaid.ShouldBe(195.89m);
        (await CustodialHttp.FundAsync(world.TenantAdmin, account, 10_000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await SetValuedThroughAsync(account, On(5, 18));

        await CloseAsync(world);

        var charges = await ChargesAsync(account);
        charges.Select(charge => (charge.Amount, charge.Unpaid)).ShouldBe([(595.89m, 0m), (357.53m, 0m)]);
        var run = (await ClosureRunsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        (run.ChargesCreated, run.CollectionsPosted).ShouldBe((1, 2));
        (await FeesAsync(account)).Skip(1).Select(fee => (fee.Amount, fee.ChargeId, fee.SourceId))
            .ShouldBe([(-195.89m, (int?)charges[0].Id, (Guid?)run.PublicId), (-357.53m, (int?)charges[1].Id, (Guid?)run.PublicId)]);
        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        (closure.AdvisoryFeeCollected, closure.PayoutAmount).ShouldBe((553.42m, 9_446.58m));
    }

    /// <summary>§1.1 K, R13: the rows before an earlier completed closure stay as they are; the closure bills the days
    /// after it.</summary>
    [Test]
    public async Task K_TheRowsBeforeAnEarlierClosure_AreNotBilled()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 50_000m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(4, 12), 50_000m);
        await SetValuedThroughAsync(account, On(4, 10));
        (await AccrueAsync(account, On(4, 10))).Accrued.ShouldBe(10);
        await InsertCompletedClosureAsync(account, On(4, 12));
        await StoreAsync(account, On(4, 13), On(5, 2), 0m);
        await StoreAsync(account, On(5, 3), On(5, 18), 50_000m);
        await SetValuedThroughAsync(account, On(5, 17));
        await AccrueAsync(account, On(5, 17));
        await SetValuedThroughAsync(account, On(5, 18));

        await CloseAsync(world);

        var k1 = (await ChargesAsync(account)).ShouldHaveSingleItem();
        (k1.PeriodFrom, k1.PeriodTo, k1.Days, k1.AccruedAmount, k1.Amount).ShouldBe((On(5, 3), On(5, 18), 16, 21.91780816m, 21.92m));
        (await RowsAsync(account)).Where(row => row.Date <= On(4, 10)).ShouldAllBe(row => row.AdvisoryFeeChargeId == null);
        (await AccountClosureHttp.ClosuresAsync(account)).Single(row => row.Status == AccountClosureStatus.InProgress)
            .PayoutAmount.ShouldBe(49_978.08m);
    }

    /// <summary>§1.1 L, R4, R6: an amount that rounds to 0 writes no charge; the run stores the day it accrued.</summary>
    [Test]
    public async Task L_AnAmountThatRoundsToNothing_WritesNoCharge()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 1m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(5, 18), 1m);
        await SetValuedThroughAsync(account, On(5, 17));
        await AccrueAsync(account, On(5, 17));
        await SetValuedThroughAsync(account, On(5, 18));

        await CloseAsync(world);

        (await ChargesAsync(account)).ShouldBeEmpty();
        (await FeesAsync(account)).ShouldBeEmpty();
        var run = (await ClosureRunsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        (run.DaysAccrued, run.ChargesCreated, run.CollectionsPosted).ShouldBe((1, 0, 0));
        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        (closure.PayoutAmount, closure.AdvisoryFeeCollected).ShouldBe((1m, 0m));
    }

    /// <summary>R6: a Tenant with no schedule accrues nothing, and a step that writes nothing stores no run.</summary>
    [Test]
    public async Task ATenantWithNoSchedule_StoresNoRun_AndTakesNoFee()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 1_000m, schedule: false);
        await StoreAsync(world.AccountId, On(4, 1), On(5, 18), 1_000m);
        await SetValuedThroughAsync(world.AccountId, On(5, 18));

        await CloseAsync(world);

        (await ClosureRunsAsync(world.Tenant.Id)).ShouldBeEmpty();
        var closure = (await AccountClosureHttp.ClosuresAsync(world.AccountId)).Single();
        (closure.PayoutAmount, closure.AdvisoryFeeCollected, closure.AdvisoryFeeWaived).ShouldBe((1_000m, 0m, 0m));
    }

    /// <summary>R3: a request before the valuation run of the day charges through the day before; the run stores the
    /// charge with no day accrued.</summary>
    [Test]
    public async Task ARequestBeforeTheValuationRunOfTheDay_ChargesThroughTheDayBefore()
    {
        var world = await GAsync();

        await CloseAsync(world);

        var charges = await ChargesAsync(world.AccountId);
        charges.Count.ShouldBe(2);
        var g2 = charges[1];
        (g2.PeriodTo, g2.Days, g2.Amount).ShouldBe((On(5, 17), 17, 93.08m));
        var run = (await ClosureRunsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        (run.DaysAccrued, run.ChargesCreated, run.CollectionsPosted).ShouldBe((0, 1, 1));
        (await AccountClosureHttp.ClosuresAsync(world.AccountId)).Single().PayoutAmount.ShouldBe(199_742.54m);
    }

    /// <summary>R2: the interest step comes first, and the fee is collected from the cash that holds the interest.</summary>
    [Test]
    public async Task TheInterestIsPostedFirst_AndTheFeeIsCollectedAfterIt()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 5_000m);
        var account = world.AccountId;
        var tenDaysAgo = Interest.InterestHttp.Today.AddDays(-10);
        await Interest.InterestDb.InsertScheduleAsync(world.Tenant.Id, "USD", tenDaysAgo);
        await Interest.InterestDb.BackdateAsync(account, tenDaysAgo);
        await Valuations.ValuationRunDb.SetCreatedAsync(account, On(3, 25));
        await StoreAsync(account, On(4, 1), On(5, 18), 5_000m);
        await SetValuedThroughAsync(account, On(5, 18));
        var gross = Interest.InterestDb.Round2(0.41095890m * 10);
        var net = gross - Interest.InterestDb.Round2(gross * 0.45m);

        await CloseAsync(world);

        var interest = (await Interest.InterestDb.PostingsAsync(account)).ShouldHaveSingleItem();
        var fee = await AccountClosureHttp.TransactionAsync((await FeesAsync(account)).ShouldHaveSingleItem().TransactionId);
        fee.Id.ShouldBeGreaterThan(interest.Id);
        fee.CashLegs.Single().Amount.ShouldBe(-6.58m);
        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        (closure.CashBalanceAtRequest, closure.AdvisoryFeeCollected).ShouldBe((5_000m + net - 6.58m, 6.58m));
    }
}
