using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Rebalances;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;
using static MyWealthV2.Application.FunctionalTests.Portfolios.AssignmentAdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Advice-assignments R12 to R15: a firm that assigns a portfolio only on advice.</summary>
[Parallelizable]
public class AdviceGateTests : TestBase
{
    private const string Rule = "This firm assigns a portfolio only on advice. ";

    [Test]
    public async Task WithTheSettingOn_AnAssignWithoutGoodAdvice_IsRefused_WithThePartThatFails()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var growth = await PortfolioAsync(token, "Growth 80/20");
        var balanced = await PortfolioAsync(token, "Balanced model");
        var account = await AccountAsync(world);
        await AssignAsync(token, account, balanced).ShouldBeAsync(HttpStatusCode.OK);
        var another = await GivenAsync(token, customer, "Assign", null, balanced, "Accepted");
        var old = await GivenAsync(token, customer, "Assign", null, growth, "Accepted",
            givenOn: DateTime.UtcNow.AddMonths(-3).ToString("yyyy-MM-dd"));
        var undecided = await GivenAsync(token, customer, "Assign", null, growth);
        var declined = await GivenAsync(token, customer, "Assign", null, growth, "Declined");
        var remove = await GivenAsync(token, customer, "Remove", account, null, "Accepted");
        await SetAsync(world.Tenant, true, 2);
        var rows = await RowsAsync();

        await ShouldFailAsync(null, "Name a recommendation of an advice record of the customer.");
        await ShouldFailAsync(null, "Name a recommendation of an advice record of the customer.", Note);
        await ShouldFailAsync(another.Recommendation, "The recommendation named is for another portfolio.");
        await ShouldFailAsync(remove.Recommendation, "The recommendation named is for another portfolio.");
        await ShouldFailAsync(old.Recommendation, "The advice named was given more than 2 months ago.");
        await ShouldFailAsync(undecided.Recommendation, "The customer has not accepted the advice named.");
        await ShouldFailAsync(declined.Recommendation, "The customer has not accepted the advice named.");

        (await PortfolioOfAsync(token, account)).GetProperty("portfolioId").GetGuid().ShouldBe(balanced);

        async Task ShouldFailAsync(Guid? recommendation, string part, string? note = null)
        {
            var response = await AssignAsync(token, account, growth, recommendation, note);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
            var problem = await ProblemResponse.ReadAsync(response);
            problem.Code.ShouldBe("advice_required");
            problem.Title.ShouldBe("Advice is required");
            problem.Detail.ShouldBe(Rule + part);
            (await RowsAsync()).ShouldBe(rows, part);
        }
    }

    [TestCase("Accepted")]
    [TestCase("AcceptedInPart")]
    public async Task WithTheSettingOn_AcceptedAdviceOfThePortfolio_IsTaken(string outcome)
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var (_, recommendation) = await GivenAsync(token, world.Customer.PublicId, "Assign", null, portfolio, outcome);
        await SetAsync(world.Tenant, true);

        var account = await AccountAsync(world);
        await AssignAsync(token, account, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.OK);

        (await StatusAsync(token, account)).ShouldBe("Follows");
    }

    [Test]
    public async Task TheChecksOfToday_AndTheRecommendation_ComeBeforeTheGate()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var account = await AccountAsync(world);
        await FollowAsync(account, portfolio);
        var external = await AccountHttp.OpenAccountAsync(
            world.TenantAdmin.AccessToken, world.Customer.PublicId, "Bank", "Brokerage", "NZD", "External");
        await SetAsync(world.Tenant, true);

        (await ProblemResponse.ReadAsync(await AssignAsync(token, external, portfolio))).Code.ShouldBe("account_not_eligible");
        (await ProblemResponse.ReadAsync(await AssignAsync(token, account, portfolio))).Code
            .ShouldBe("portfolio_already_assigned");
        await ShouldBeRefusedAsync(
            await AssignAsync(token, await AccountAsync(world, name: "New"), portfolio, Guid.NewGuid()),
            "RecommendationId",
            RecommendationMessage);

        // R15: a SystemAdmin cannot name advice, so it assigns nothing here.
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        (await ProblemResponse.ReadAsync(await AssignAsync(system, await AccountAsync(world, name: "Newer"), portfolio))).Code
            .ShouldBe("advice_required");
    }

    [Test]
    public async Task AnAssignmentFromBeforeTheSetting_Stays_IsRebalancedAndLinked_AndIsTakenOff()
    {
        var world = await RebalanceWorld.CreateAsync();
        await SetAsync(world.Tenant, true);

        (await world.ProposeAsync()).Status.ShouldBe("Proposed");
        var weightChange = await RebalanceJobTests.ChangeWeightsAsync(world);
        await RebalanceJobTests.RunJobAsync(world, weightChange);
        TextOf(await RebalanceHttp.GetAsync(world.Adviser, weightChange), "status").ShouldBe("Proposed");
        await RebalanceHttp.ConfirmedAsync(world.Adviser, weightChange);
        await LinkAsync(world.Adviser, world.AccountId, adviceNote: Note).ShouldBeAsync(HttpStatusCode.NoContent);
        (await StatusAsync(world.Adviser, world.AccountId)).ShouldBe("NoAdvice");
        await Send(HttpMethod.Delete, PathOf(world.AccountId), world.Adviser).ShouldBeAsync(HttpStatusCode.NoContent);

        await SetAsync(world.Tenant, false);
        await AssignAsync(world.Adviser, await SecondAccountAsync(), world.PortfolioId).ShouldBeAsync(HttpStatusCode.OK);

        Task<Guid> SecondAccountAsync() => AccountHttp.OpenAccountAsync(
            world.TenantAdmin, world.Orders.Customer.PublicId, "Second", "Brokerage", "USD", "Custodial");
    }
}
