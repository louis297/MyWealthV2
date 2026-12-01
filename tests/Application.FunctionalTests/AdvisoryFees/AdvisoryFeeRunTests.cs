using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Application.Common.Security;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R18–R21: an advisory fee run of one Tenant, which accounts it accrues, a completed
/// closure, a failure, and the stored run.</summary>
[Parallelizable]
public class AdvisoryFeeRunTests : TestBase
{
    /// <summary>§8.1: the run of Friday 22 January, for a Tenant with that one account.</summary>
    [Test]
    public async Task ARun_IsStoredWithItsCounts_AndNamesTheRowsItStored()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await SetValuedThroughAsync(world.AccountId, Day(1, 20));

        var run = await RunAsync(world.TenantId, Day(1, 20));

        run.ShouldSatisfyAllConditions(
            row => row.TenantId.ShouldBe(world.TenantId),
            row => row.ThroughDate.ShouldBe(Day(1, 20)),
            row => row.Trigger.ShouldBe(AdvisoryFeeRunTrigger.Scheduled),
            row => row.RanByUserId.ShouldBeNull(),
            row => row.CompletedAt.ShouldNotBeNull(),
            row => row.AccountsProcessed.ShouldBe(1),
            row => row.AccountsFailed.ShouldBe(0),
            row => row.DaysAccrued.ShouldBe(3),
            row => row.DaysIncomplete.ShouldBe(0),
            row => row.CreatedBy.ShouldBe(SystemActor.Name));
        var rows = await RowsAsync(world.AccountId);
        rows.Select(row => row.AdvisoryFeeRunId).ShouldAllBe(id => id == run.Id);
        rows.Sum(row => row.Amount).ShouldBe(47.26027398m);

        var repeat = await RunAsync(world.TenantId, Day(1, 20));
        (repeat.AccountsProcessed, repeat.DaysAccrued).ShouldBe((0, 0));
    }

    [Test]
    public async Task AnIncompleteDay_IsCounted()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await SetValuedThroughAsync(world.AccountId, Day(2, 19));

        var run = await RunAsync(world.TenantId, Day(2, 19));

        (run.AccountsProcessed, run.DaysAccrued, run.DaysIncomplete).ShouldBe((1, 33, 2));
    }

    [Test]
    public async Task AThroughDateAfterTheLastFinalDay_IsRefused()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();

        await Should.ThrowAsync<InvalidOperationException>(() => RunAsync(world.TenantId, ValuationRunDb.LastFinalDay.AddDays(1)));
    }

    /// <summary>R18: a Closed and an External account are skipped; a disabled Tenant and a Disabled Customer do not
    /// stop the accrual.</summary>
    [Test]
    public async Task ClosedAndExternalAccounts_AreSkipped_ADisabledTenantAndCustomer_AreAccrued()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var token = world.Nominated.AdviserToken.AccessToken;
        var customer = world.Nominated.Customer.PublicId;
        var closed = await InterestHttp.OpenCustodialAsync(world.TenantId, token, customer, "NZD");
        await AccountClosureHttp.RequestAsync(token, closed);
        var external = await CustodialHttp.OpenExternalAsync(token, customer, currency: "NZD");
        foreach (var account in new[] { closed, external })
        {
            await ValuationRunDb.SetCreatedAsync(account, Day(1, 11));
            await StoreAsync(account, Day(1, 11), Day(1, 20), 600_000m);
            await SetValuedThroughAsync(account, Day(1, 20));
        }

        await SetValuedThroughAsync(world.AccountId, Day(1, 20));
        await SetUserStatusAsync(customer, UserStatus.Disabled);
        await TenantDisabler.DisableAsync(world.TenantId);

        var run = await RunAsync(world.TenantId, Day(1, 20));

        (run.AccountsProcessed, run.DaysAccrued).ShouldBe((1, 3));
        (await RowsAsync(world.AccountId)).Count.ShouldBe(3);
        (await RowsAsync(closed)).ShouldBeEmpty();
        (await RowsAsync(external)).ShouldBeEmpty();
        (await AccruedThroughAsync(external)).ShouldBeNull();
        (await AccruedThroughAsync(closed)).ShouldBeNull();
    }

    /// <summary>R18: a closing account is skipped and its date stays; when its closure is cancelled, the next run
    /// accrues the days in between.</summary>
    [Test]
    public async Task AClosingAccount_IsSkipped_AndCaughtUpAfterTheClosureIsCancelled()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var tenantId = world.Tenant.Id;
        await InsertScheduleAsync(tenantId, "USD", Day(1, 18), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, Day(1, 11));
        await StoreAsync(world.AccountId, Day(1, 11), Day(1, 24), 1_000.00m);
        await SetValuedThroughAsync(world.AccountId, Day(1, 18));
        (await RunAsync(tenantId, Day(1, 18))).DaysAccrued.ShouldBe(1);

        var closure = await AccountClosureHttp.RequestAsync(world.Adviser, world.AccountId, world.NominatedBankAccountId);
        await SetValuedThroughAsync(world.AccountId, Day(1, 22));
        var whileClosing = await RunAsync(tenantId, Day(1, 22));
        (whileClosing.AccountsProcessed, whileClosing.DaysAccrued).ShouldBe((0, 0));
        (await AccruedThroughAsync(world.AccountId)).ShouldBe(Day(1, 18));

        var withdrawal = await AccountClosureHttp.WithdrawalIdAsync(world.TenantAdmin, world.AccountId, closure);
        (await WithdrawalHttp.ActAsync(world.Adviser, withdrawal, "cancel")).IsSuccessStatusCode.ShouldBeTrue();
        var after = await RunAsync(tenantId, Day(1, 22));

        (after.AccountsProcessed, after.DaysAccrued).ShouldBe((1, 4));
        (await RowsAsync(world.AccountId)).Select(row => row.Date).ShouldBe(ValuationRunDb.Days(Day(1, 18), Day(1, 22)).ToList());
        (await RowsAsync(world.AccountId)).ShouldAllBe(row => row.Amount == 0.02739726m);
    }

    /// <summary>R19: a reopened account is accrued from the day after its closure completed; the days before it are not
    /// accrued afterwards.</summary>
    [Test]
    public async Task AReopenedAccount_IsAccruedFromTheDayAfterItsClosureCompleted()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var token = world.Nominated.AdviserToken.AccessToken;
        await AccountClosureHttp.RequestAsync(token, world.AccountId);
        await ValuationRunDb.SetClosureCompletedAsync(world.AccountId, Day(1, 21));
        await SetValuedThroughAsync(world.AccountId, Day(1, 24));
        (await RunAsync(world.TenantId, Day(1, 24))).AccountsProcessed.ShouldBe(0);

        await AccountClosureHttp.ReopenAsync(world.Nominated.TenantAdmin.AccessToken, world.AccountId);
        var run = await RunAsync(world.TenantId, Day(1, 24));

        (run.AccountsProcessed, run.DaysAccrued).ShouldBe((1, 3));
        (await RowsAsync(world.AccountId)).Select(row => row.Date).ShouldBe(ValuationRunDb.Days(Day(1, 22), Day(1, 24)).ToList());
    }

    /// <summary>R20: a failure on one account rolls it back and is counted; the others go on; the next run takes it
    /// up where its date stands.</summary>
    [Test]
    public async Task AFailureOnOneAccount_IsCounted_TheOthersGoOn_AndTheNextRunTakesItUp()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var second = await InterestHttp.OpenCustodialAsync(
            world.TenantId, world.Nominated.AdviserToken.AccessToken, world.Nominated.Customer.PublicId, "NZD");
        await ValuationRunDb.SetCreatedAsync(second, Day(1, 11));
        await StoreAsync(second, Day(1, 11), Day(1, 20), 600_000m);
        await SetValuedThroughAsync(second, Day(1, 20));
        await SetValuedThroughAsync(world.AccountId, Day(1, 20));
        await DeleteStoredAsync(world.AccountId, Day(1, 19));

        var failed = await RunAsync(world.TenantId, Day(1, 20));

        (failed.AccountsProcessed, failed.AccountsFailed, failed.DaysAccrued).ShouldBe((2, 1, 3));
        (await RowsAsync(world.AccountId)).ShouldBeEmpty();
        (await AccruedThroughAsync(world.AccountId)).ShouldBeNull();
        (await RowsAsync(second)).Count.ShouldBe(3);

        await StoreAsync(world.AccountId, Day(1, 19), Day(1, 19), 600_000m);
        var next = await RunAsync(world.TenantId, Day(1, 20));

        (next.AccountsProcessed, next.AccountsFailed, next.DaysAccrued).ShouldBe((1, 0, 3));
        (await AccruedThroughAsync(world.AccountId)).ShouldBe(Day(1, 20));
    }

    /// <summary>R21: a manual run names its person.</summary>
    [Test]
    public async Task AManualRun_NamesItsPerson()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();

        var run = await RunAsync(world.TenantId, Day(1, 20), AdvisoryFeeRunTrigger.Manual, world.Nominated.Adviser.Id);

        (run.Trigger, run.RanByUserId).ShouldBe((AdvisoryFeeRunTrigger.Manual, (int?)world.Nominated.Adviser.Id));
        (run.AccountsProcessed, run.DaysAccrued).ShouldBe((0, 0));
    }
}
