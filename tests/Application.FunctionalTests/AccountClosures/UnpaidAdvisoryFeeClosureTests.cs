using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AccountClosures.ClosureFeeWorld;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AccountClosures;

/// <summary>Advisory-fee-at-closure R1, R7, R9: an unpaid advisory fee no longer stops a closure; the request collects it,
/// and what the cash does not cover is refused or, at a TenantAdmin's request, waived; §1.1 H.</summary>
[Parallelizable]
public class UnpaidAdvisoryFeeClosureTests : TestBase
{
    private const string CashShortMessage =
        "The cash of this account does not cover its advisory fee: 40.84 USD would be left unpaid. A firm administrator can close the account and waive it.";

    /// <summary>R9: the refusal of advisory-fee-collection R21 is gone; the unpaid fee is collected before the payout.</summary>
    [Test]
    public async Task AnUnpaidFeeThatTheCashCovers_IsCollected_AndTheAccountIsClosed()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 400m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(4, 30), 800_000m);
        await SetValuedThroughAsync(account, On(4, 30));
        await AccrueAsync(account, On(4, 30));
        (await CustodialHttp.FundAsync(world.TenantAdmin, account, 1_000m)).IsSuccessStatusCode.ShouldBeTrue();

        await CloseAsync(world);

        (await ChargesAsync(account)).Single().Unpaid.ShouldBe(0m);
        (await FeesAsync(account)).Select(fee => fee.Amount).ShouldBe([-400.00m, -195.89m]);
        var run = (await ClosureRunsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        (run.DaysAccrued, run.ChargesCreated, run.CollectionsPosted).ShouldBe((0, 0, 1));
        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        (closure.AdvisoryFeeCollected, closure.PayoutAmount).ShouldBe((195.89m, 804.11m));
    }

    /// <summary>§1.1 H: 3.00 of cash, and 1 to 18 May accrued on the securities transferred out on 17 May.</summary>
    private static async Task<WithdrawalWorld> HAsync()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 3m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(4, 30), 0m);
        await StoreAsync(account, On(5, 1), On(5, 16), 100_003m);
        await StoreAsync(account, On(5, 17), On(5, 18), 3m);
        await SetValuedThroughAsync(account, On(5, 17));
        await AccrueAsync(account, On(5, 17));
        await SetValuedThroughAsync(account, On(5, 18));
        return world;
    }

    private static Dictionary<string, object?> Body(WithdrawalWorld world, object? waive)
    {
        var body = AccountClosureHttp.Body(world.NominatedBankAccountId);
        body["waiveAdvisoryFee"] = waive;
        return body;
    }

    [Test]
    public async Task H_ByAnAdviser_IsRefused_AndNothingIsWritten()
    {
        var world = await HAsync();
        var account = world.AccountId;
        var key = Guid.NewGuid();

        var response = await AccountClosureHttp.PostAsync(world.Adviser, account, AccountClosureHttp.Body(world.NominatedBankAccountId), key);

        (await CustodialHttp.ErrorsAsync(response))["AccountId"].ShouldBe([CashShortMessage]);
        (await RowsAsync(account)).Max(row => row.Date).ShouldBe(On(5, 17));
        (await AccruedThroughAsync(account)).ShouldBe(On(5, 17));
        (await ChargesAsync(account)).ShouldBeEmpty();
        (await FeesAsync(account)).ShouldBeEmpty();
        (await ClosureRunsAsync(world.Tenant.Id)).ShouldBeEmpty();
        (await Interest.InterestDb.RunsAsync(world.Tenant.Id)).ShouldBeEmpty();
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
        (await AccountClosureHttp.ClosuresAsync(account)).ShouldBeEmpty();
        (await CashAsync(account)).ShouldBe(3m);
    }

    [Test]
    public async Task H_AnAdviserWhoAsksToWaive_IsForbidden()
    {
        var world = await HAsync();

        var response = await AccountClosureHttp.PostAsync(world.Adviser, world.AccountId, Body(world, true));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync());
        (await ChargesAsync(world.AccountId)).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase(false)]
    public async Task H_ATenantAdminWhoDoesNotAskToWaive_IsRefused(bool? waive)
    {
        var world = await HAsync();

        var response = await AccountClosureHttp.PostAsync(world.TenantAdmin, world.AccountId, Body(world, waive));

        (await CustodialHttp.ErrorsAsync(response))["AccountId"].ShouldBe([CashShortMessage]);
        (await ChargesAsync(world.AccountId)).ShouldBeEmpty();
    }

    [Test]
    public async Task H_ATenantAdminWhoAsksToWaive_ClosesTheAccount_AndWaivesWhatIsLeft()
    {
        var world = await HAsync();
        var account = world.AccountId;

        var response = await AccountClosureHttp.PostAsync(world.TenantAdmin, account, Body(world, true));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        closure.ShouldSatisfyAllConditions(
            item => item.Status.ShouldBe(AccountClosureStatus.Completed),
            item => item.CashBalanceAtRequest.ShouldBe(0m),
            item => item.AdvisoryFeeCollected.ShouldBe(3.00m),
            item => item.AdvisoryFeeWaived.ShouldBe(40.84m),
            item => item.PayoutAmount.ShouldBe(0m),
            item => item.WithdrawalId.ShouldBeNull());
        var h1 = (await ChargesAsync(account)).ShouldHaveSingleItem();
        h1.ShouldSatisfyAllConditions(
            charge => (charge.PeriodFrom, charge.PeriodTo, charge.Days).ShouldBe((On(5, 1), On(5, 18), 18)),
            charge => charge.AccruedAmount.ShouldBe(43.83709590m),
            charge => charge.Amount.ShouldBe(43.84m),
            charge => charge.AverageValue.ShouldBe(88_891.8889m),
            charge => charge.CollectedAmount.ShouldBe(3.00m),
            charge => charge.WaivedAmount.ShouldBe(40.84m),
            charge => charge.Unpaid.ShouldBe(0m),
            charge => charge.WaiveNote.ShouldBe("Not collected when the account was closed."),
            charge => charge.WaivedByUserId.ShouldBe(closure.RequestedByUserId),
            charge => charge.WaivedAt.ShouldBe(closure.RequestedAt));
        (await FeesAsync(account)).Select(fee => fee.Amount).ShouldBe([-3.00m]);
        (await CashAsync(account)).ShouldBe(0m);
        (await AccountClosureHttp.WithdrawalsAsync(account)).ShouldBeEmpty();
        (await AccountClosureHttp.AccountAsync(world.TenantAdmin, account)).GetProperty("status").GetString().ShouldBe("Closed");
    }

    /// <summary>R8: a fee that takes the whole collectable cash leaves no payout and waives nothing; the Account is
    /// closed at once, also by an Adviser.</summary>
    [Test]
    public async Task AFeeThatTakesTheCashExactly_ClosesTheAccountAtOnce_AndWaivesNothing()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 98.55m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(4, 30), 0m);
        await StoreAsync(account, On(5, 1), On(5, 1), 200_000m);
        await StoreAsync(account, On(5, 2), On(5, 18), 199_835.62m);
        await SetValuedThroughAsync(account, On(5, 18));

        await CloseAsync(world);

        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        (closure.Status, closure.AdvisoryFeeCollected, closure.AdvisoryFeeWaived, closure.PayoutAmount)
            .ShouldBe((AccountClosureStatus.Completed, 98.55m, 0m, 0m));
        (await ChargesAsync(account)).Single().WaivedAmount.ShouldBe(0m);
    }

    /// <summary>R7: <c>waiveAdvisoryFee</c> is not used when nothing is left unpaid.</summary>
    [Test]
    public async Task WaiveWithNothingLeftUnpaid_ChangesNothing()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 1_000m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(5, 18), 1_000m);
        await SetValuedThroughAsync(account, On(5, 18));

        var response = await AccountClosureHttp.PostAsync(world.TenantAdmin, account, Body(world, true));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        (closure.Status, closure.AdvisoryFeeCollected, closure.AdvisoryFeeWaived, closure.PayoutAmount)
            .ShouldBe((AccountClosureStatus.InProgress, 1.32m, 0m, 998.68m));
        (await ChargesAsync(account)).Single().WaivedAmount.ShouldBe(0m);
    }

    [Test]
    public async Task AWaiveThatIsNotTrueOrFalse_IsRefused()
    {
        var world = await HAsync();

        var response = await AccountClosureHttp.PostAsync(world.TenantAdmin, world.AccountId, Body(world, "yes"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await ChargesAsync(world.AccountId)).ShouldBeEmpty();
    }
}
