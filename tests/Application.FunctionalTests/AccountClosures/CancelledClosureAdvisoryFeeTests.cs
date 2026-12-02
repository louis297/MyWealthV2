using System.Net;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AccountClosures.ClosureFeeWorld;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AccountClosures;

/// <summary>Advisory-fee-at-closure R11: a closure that ends with its withdrawal keeps what its fee step wrote, and the
/// daily run takes the Account up again; §1.1 J.</summary>
[Parallelizable]
public class CancelledClosureAdvisoryFeeTests : TestBase
{
    [TestCase("reject", AccountClosureCancelReason.WithdrawalRejected)]
    [TestCase("cancel", AccountClosureCancelReason.WithdrawalCancelled)]
    [TestCase("fail", AccountClosureCancelReason.PaymentFailed)]
    public async Task J_KeepsWhatTheClosureCollected_AndTheRestOfMayIsASecondCharge(
        string end, AccountClosureCancelReason reason)
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 200_000m);
        var account = world.AccountId;
        await StoreAsync(account, On(4, 1), On(5, 1), 200_000m);
        await StoreAsync(account, On(5, 2), On(5, 19), 199_835.62m);
        await StoreAsync(account, On(5, 20), On(5, 31), 199_737.07m);
        await SetValuedThroughAsync(account, On(4, 30));
        await AccrueAsync(account, On(4, 30));
        await SetValuedThroughAsync(account, On(5, 17));
        await AccrueAsync(account, On(5, 17));
        await SetValuedThroughAsync(account, On(5, 18));
        var closureId = await CloseAsync(world);

        await EndAsync(world, closureId, end);

        var closure = (await AccountClosureHttp.ClosuresAsync(account)).Single();
        (closure.Status, closure.CancelReason).ShouldBe((AccountClosureStatus.Cancelled, (AccountClosureCancelReason?)reason));
        (await ChargesAsync(account)).Select(charge => (charge.Amount, charge.CollectedAmount)).ShouldBe([(164.38m, 164.38m), (98.55m, 98.55m)]);
        (await FeesAsync(account)).Select(fee => fee.Amount).ShouldBe([-164.38m, -98.55m]);
        (await ClosureRunsAsync(world.Tenant.Id)).Count.ShouldBe(1);
        (await CashAsync(account)).ShouldBe(199_737.07m);

        // Fri 21 May 13:30, through Wed 19 May.
        await SetValuedThroughAsync(account, On(5, 19));
        await RunAsync(world.Tenant.Id, On(5, 19));
        (await RowsAsync(account)).Last().ShouldSatisfyAllConditions(
            row => row.Date.ShouldBe(On(5, 19)),
            row => row.Amount.ShouldBe(5.47494849m));

        // Wed 2 June 13:30, through Mon 31 May: the days it was closing are accrued, and May is billed again.
        await SetValuedThroughAsync(account, On(5, 31));
        await RunAsync(world.Tenant.Id, On(5, 31));
        var j3 = (await ChargesAsync(account))[2];
        j3.ShouldSatisfyAllConditions(
            charge => (charge.PeriodFrom, charge.PeriodTo, charge.Days).ShouldBe((On(5, 19), On(5, 31), 13)),
            charge => charge.AccruedAmount.ShouldBe(71.14193037m),
            charge => charge.Amount.ShouldBe(71.14m),
            charge => charge.AverageValue.ShouldBe(199_744.6508m),
            charge => charge.CollectedAmount.ShouldBe(71.14m));
        (await CashAsync(account)).ShouldBe(199_665.93m);
    }

    private static async Task EndAsync(WithdrawalWorld world, Guid closureId, string end)
    {
        if (end == "fail")
        {
            BankFeedHttp.Payments.Answer(BankPaymentResult.Rejected(PaymentRejectReason.AccountClosed));
            await AccountClosureHttp.ApproveAndSendAsync(world, closureId);
            return;
        }

        var withdrawal = await AccountClosureHttp.WithdrawalIdAsync(world.TenantAdmin, world.AccountId, closureId);
        var response = end == "reject"
            ? await WithdrawalHttp.ActAsync(world.TenantAdmin, withdrawal, "reject", "Customer changed their mind")
            : await WithdrawalHttp.ActAsync(world.Adviser, withdrawal, "cancel");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }
}
