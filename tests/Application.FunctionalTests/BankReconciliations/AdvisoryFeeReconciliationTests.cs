using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;
using static MyWealthV2.Application.FunctionalTests.BankReconciliations.BankReconciliationHttp;

namespace MyWealthV2.Application.FunctionalTests.BankReconciliations;

/// <summary>Advisory-fee-collection R31: the advisory fees collected and not taken out of the trust account are the
/// known difference <c>AdvisoryFees</c>, and not other ledger cash.</summary>
[Parallelizable]
public class AdvisoryFeeReconciliationTests : TestBase
{
    /// <summary>§1.1 A in USD: 400.00 taken on Sunday 2 May and 195.89 after a deposit of 1,000.00.</summary>
    [Test]
    public async Task TheCollectedFees_AreTheKnownDifferenceAdvisoryFees_AndTheRunIsAgreed()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 800_000m);
        await world.ReceiveAsync(400.00m, world.DepositReference);
        await AccrueAsync(world.AccountId, On(4, 30));
        await world.ReceiveAsync(1_000.00m, world.DepositReference);
        await AccrueAsync(world.AccountId, On(4, 30));
        (await FeesAsync(world.AccountId)).Count.ShouldBe(2);

        var run = await RunAndGetAsync(world.TenantAdmin.AccessToken, world.ClientMoney.PublicId);

        Status(run).ShouldBe("Agreed");
        Items(run).ShouldBe([("AdvisoryFees", "Known", 595.89m, 2)]);
        Decimal(run, "difference").ShouldBe(595.89m);
    }
}
