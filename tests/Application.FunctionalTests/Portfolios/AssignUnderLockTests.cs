using System.Net;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Portfolios R33: an assign checks what it checks under the locks it takes, so what another caller wrote while it waited
/// counts.</summary>
[Parallelizable]
public class AssignUnderLockTests : TestBase
{
    [Test]
    public async Task AnOrderPlacedWhileTheAssignWaitsForTheAccount_RefusesIt()
    {
        var world = await OrderWorld.CreateAsync();
        var portfolio = await CustodialHttp.ReadIdAsync(await PortfolioHttp.Send(HttpMethod.Post, "/portfolios", world.TenantAdmin, new
        {
            name = "Growth 80/20",
            baseCurrency = "USD",
            cashResidualPercent = 0m,
            minimumTrade = 1m,
            lines = new[] { new { instrumentId = world.InstrumentId, targetWeight = 100m } }
        }));
        var order = await world.PlaceAsync("Buy", 1m);
        (await OrderHttp.CancelAsync(world.Adviser, order)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var account = await HeldRow.OfAsync("Accounts", world.AccountId);
        var assign = AssignmentAdviceHttp.AssignAsync(world.TenantAdmin, world.AccountId, portfolio);
        await account.WaitedForAsync(assign);
        await account.WriteAsync("UPDATE [Orders] SET [Status] = 0, [ClosedAt] = NULL WHERE [PublicId] = @id", order);
        await account.CommitAsync();

        await ShouldBeRefusedAsync(
            await assign, "account_not_eligible", "Cancel the account's open orders before assigning a portfolio.");
        (await AssignmentAdviceHttp.RowsAsync()).Assignments.ShouldBe(0);
    }

    [Test]
    public async Task APortfolioDisabledWhileTheAssignWaits_IsNotAssigned()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var account = await AdviceHttp.AccountAsync(world);
        var id = await AdviceHttp.PortfolioAsync(token, "Growth 80/20");

        await using var portfolio = await HeldRow.OfAsync("Portfolios", id);
        var assign = AssignmentAdviceHttp.AssignAsync(token, account, id);
        await portfolio.WaitedForAsync(assign);
        await portfolio.WriteAsync("UPDATE [Portfolios] SET [IsActive] = 0 WHERE [PublicId] = @id", id);
        await portfolio.CommitAsync();

        await ShouldBeRefusedAsync(await assign, "portfolio_inactive", "The portfolio is disabled.");
        (await AssignmentAdviceHttp.RowsAsync()).Assignments.ShouldBe(0);
    }

    /// <summary>R22: the other side. The disabling takes the lock of the assign, and removes an assignment that was made while it
    /// waited.</summary>
    [Test]
    public async Task AnAssignmentMadeWhileTheDisablingWaits_IsRemovedWithTheOthers()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await AdviceHttp.PortfolioAsync(token, "Growth 80/20");
        var other = await AdviceHttp.PortfolioAsync(token, "Balanced model");
        var account = await AdviceHttp.AccountAsync(world);
        await AssignmentAdviceHttp.AssignAsync(token, account, other).ShouldBeAsync(HttpStatusCode.OK);
        var item = await AdviceHttp.ReadAsync(await AdviceHttp.Send(HttpMethod.Get, $"/portfolios/{id}", token));

        await using var portfolio = await HeldRow.OfAsync("Portfolios", id);
        var disable = AdviceHttp.Send(
            HttpMethod.Post, $"/portfolios/{id}/disable", token, new { rowVersion = AdviceHttp.RowVersionOf(item) });
        await portfolio.WaitedForAsync(disable);
        await portfolio.WriteAsync(
            "UPDATE [AccountPortfolioAssignments] SET [PortfolioId] = (SELECT [Id] FROM [Portfolios] WHERE [PublicId] = @id)", id);
        await portfolio.CommitAsync();

        await disable.ShouldBeAsync(HttpStatusCode.NoContent);
        (await AdviceHttp.InDatabaseAsync(db => db.AccountPortfolioAssignments.IgnoreQueryFilters().AsNoTracking().SingleAsync()))
            .Status.ShouldBe(AssignmentStatus.Removed);
    }

    private static async Task ShouldBeRefusedAsync(HttpResponseMessage response, string code, string detail)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        var problem = await ProblemResponse.ReadAsync(response);
        (problem.Code, problem.Detail).ShouldBe((code, detail));
    }
}
