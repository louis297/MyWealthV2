using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.AccountClosures.ClosureFeeWorld;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AccountClosures;

/// <summary>Advisory-fee-at-closure R7, R9: an unpaid advisory fee no longer stops a closure; the request collects it,
/// and what the cash does not cover is refused or, at a TenantAdmin's request, waived.</summary>
[Parallelizable]
public class UnpaidAdvisoryFeeClosureTests : TestBase
{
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
}
