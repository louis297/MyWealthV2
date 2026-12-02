using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AccountClosures;

/// <summary>Advisory-fee-collection R21: an account closure is refused while an advisory fee is unpaid; accruals not
/// billed yet do not stop it.</summary>
[Parallelizable]
public class UnpaidAdvisoryFeeClosureTests : TestBase
{
    [Test]
    public async Task AClosure_IsRefusedWhileAnAdvisoryFeeIsUnpaid()
    {
        var world = await WithdrawalWorld.CreateAsync(funding: 400.00m);
        await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 800_000m);
        await AccrueAsync(world.AccountId, On(4, 30));

        var response = await AccountClosureHttp.PostAsync(world.Adviser, world.AccountId, AccountClosureHttp.Body());

        (await CustodialHttp.ErrorsAsync(response))["AccountId"].ShouldBe([
            "This account has an unpaid advisory fee of 195.89 USD. It must be collected or waived before the account can be closed."
        ]);
    }

    [Test]
    public async Task AccrualsNotBilledYet_DoNotStopAClosure()
    {
        var world = await WithdrawalWorld.CreateAsync(funding: 0m);
        await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 20), 800_000m);
        (await AccrueAsync(world.AccountId, On(4, 20))).Accrued.ShouldBe(20);

        var response = await AccountClosureHttp.PostAsync(world.Adviser, world.AccountId, AccountClosureHttp.Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }
}
