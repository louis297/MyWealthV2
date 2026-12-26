using System.Net;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R36 (docs/features/fund-dealing.md): what a waiting instruction, a redemption whose money has not come
/// and a holding of units stop on the account of a Customer and on the account of the fund.</summary>
[Parallelizable]
public class DealingRefusalTests : TestBase
{
    private const string Waiting = "Applications and redemptions must be dealt or cancelled before the account can be closed.";
    private const string NotArrived = "The money of a redemption must arrive before the account can be closed.";
    private const string NoPortfolio = "An account that holds units of a managed fund cannot follow a portfolio.";

    private static async Task ShouldNotCloseAsync(DealingWorld world, Guid accountId, string message) =>
        await FundHttp.ShouldRefuseAsync(
            await AccountClosureHttp.PostAsync(world.Adviser, accountId, AccountClosureHttp.Body()), "AccountId", message);

    [Test]
    public async Task AnAccountWithAWaitingInstruction_IsNotClosed()
    {
        var world = await DealingWorld.CreateAsync();
        var application = await DealingHttp.EnterAsync(world.Adviser, world.Application(10m));
        await DealingHttp.EnterAsync(world.Adviser, world.Redemption("All"));

        await ShouldNotCloseAsync(world, world.CashId, Waiting);
        await ShouldNotCloseAsync(world, world.HolderId, Waiting);

        // The one that was cancelled stops nothing: the account is asked for the bank account of its payout next.
        (await DealingHttp.CancelAsync(world.Adviser, application)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var next = await AccountClosureHttp.PostAsync(world.Adviser, world.CashId, AccountClosureHttp.Body());
        (await next.Content.ReadAsStringAsync()).ShouldNotContain(Waiting);
    }

    [Test]
    public async Task AnAccountWhoseRedemptionIsNotPaid_IsNotClosed_UntilTheMoneyArrived()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.All, null, Day(1));
        await world.Units.RunAsync(1);

        await ShouldNotCloseAsync(world, world.HolderId, NotArrived);

        await DealingSettlementDb.PayAsync(world, (await DealingSettlementDb.OfAsync(world.FundId)).Single());
        var payee = await NominatedBankAccountHttp.AddAsync(world.Adviser, world.Fund.People.Customer.PublicId, currency: "NZD");
        await NominatedBankAccountHttp.VerifyAsync(world.Admin, payee);
        await AccountClosureHttp.RequestAsync(world.Adviser, world.HolderId, payee);
    }

    [Test]
    public async Task AnAccountWithUnits_OrAWaitingApplication_FollowsNoPortfolio()
    {
        var world = await DealingWorld.CreateAsync();
        var portfolio = await AccountClosureHttp.CreatePortfolioAsync(world.Admin);
        var application = await DealingHttp.EnterAsync(world.Adviser, world.Application(10m));

        foreach (var account in new[] { world.HolderId, world.CashId })
        {
            var problem = await FundHttp.JsonAsync(
                await AssignmentAdviceHttp.AssignAsync(world.Adviser, account, portfolio), HttpStatusCode.BadRequest);
            (FundHttp.Text(problem, "code"), FundHttp.Text(problem, "detail")).ShouldBe(("account_not_eligible", NoPortfolio), problem.ToString());
        }

        (await DealingHttp.CancelAsync(world.Adviser, application)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var assigned = await AssignmentAdviceHttp.AssignAsync(world.Adviser, world.CashId, portfolio);
        (await assigned.Content.ReadAsStringAsync()).ShouldNotContain(NoPortfolio);
    }

    /// <summary>The close asks for no cash and no holding first (managed-funds R14), so each case has none.</summary>
    [Test]
    public async Task TheAccountOfTheFundInItsBaseCurrency_StaysOpen_WhileSomebodyHasAPartInTheFund()
    {
        var world = await DealingWorld.CreateAsync();
        await DealingSettlementDb.SpendAsync(world, 1_000_000m);
        await ShouldStayOpenAsync("Cannot close an account while the fund has units on issue.");

        await FundAccountHttp.AddCashAsync(world.Units.CashAccountId, 1_000_000m);
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.All, null, Day(1));
        await world.Units.RunAsync(1);
        await DealingSettlementDb.SpendAsync(world, 1_000_000m);
        await ShouldStayOpenAsync("Cannot close an account while a dealing settlement of the fund is not completed.");

        await DealingHttp.EnterAsync(world.Adviser, world.Application(10m));
        await ShouldStayOpenAsync("Cannot close an account while an application or a redemption of the fund waits.");

        // Another currency of the fund deals with nobody.
        var other = await world.Fund.OpenAsync("USD");
        (await FundAccountHttp.SetOpenAsync(world.Admin, other, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return;

        async Task ShouldStayOpenAsync(string message)
        {
            await FundHttp.ShouldRefuseAsync(
                await FundAccountHttp.SetOpenAsync(world.Admin, world.Units.CashAccountId, open: false), string.Empty, message);
            (await FundAccountHttp.FindAsync(world.Units.CashAccountId)).Status.ShouldBe(AccountStatus.Open);
        }
    }
}
