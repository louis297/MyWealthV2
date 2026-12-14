using System.Net;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.BankFeed;

/// <summary>Due-diligence-decision R33, R36: a receipt for a restricted Customer waits in suspense with the reason
/// <c>CustomerRestricted</c>, a match by hand is refused, and a lift replays nothing.</summary>
[Parallelizable]
public class RestrictedCustomerDepositTests : TestBase
{
    [Test]
    public async Task AReceiptForARestrictedCustomer_IsUnmatchedCustomerRestricted_AndPostsNothing()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var line = await world.ReceiveAsync(500m, world.DepositReference);

        line.Status.ShouldBe(BankStatementLineStatus.Unmatched);
        line.UnmatchedReason.ShouldBe(UnmatchedReason.CustomerRestricted);
        (await world.CashBalanceAsync()).ShouldBe(0m);
        var item = await StatementLineHttp.GetAsync(world.TenantAdmin.AccessToken, line.PublicId);
        item.GetProperty("unmatchedReason").GetString().ShouldBe("CustomerRestricted");
    }

    [Test]
    public async Task ADisabledCustomer_IsCustomerDisabled_BeforeARestriction()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, disabled: true);

        var line = await world.ReceiveAsync(500m, world.DepositReference);

        line.UnmatchedReason.ShouldBe(UnmatchedReason.CustomerDisabled);
    }

    [Test]
    public async Task ALift_LeavesTheLineInSuspense_AndAMatchByHand_IsRefusedUntilTheLift()
    {
        var world = await DepositMatchingWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var restriction = await RestrictionHttp.RestrictAsync(token, world.Customer.PublicId);
        var line = await world.ReceiveAsync(500m, world.DepositReference);

        await RestrictionHttp.ShouldBeRestrictedAsync(
            await StatementLineHttp.ActAsync(token, line.PublicId, "match", new() { ["accountId"] = world.AccountId }),
            "match a receipt to an account of the customer");

        await RestrictionHttp.LiftAsync(token, world.Customer.PublicId, restriction);
        await BankFeedHttp.RunAsync();
        (await BankFeedHttp.LineAsync(line.OutsideId)).Status.ShouldBe(BankStatementLineStatus.Unmatched);
        (await world.CashBalanceAsync()).ShouldBe(0m);

        var match = await StatementLineHttp.ActAsync(token, line.PublicId, "match", new() { ["accountId"] = world.AccountId });
        match.StatusCode.ShouldBe(HttpStatusCode.NoContent, await match.Content.ReadAsStringAsync());
        (await world.CashBalanceAsync()).ShouldBe(500m);
    }
}
