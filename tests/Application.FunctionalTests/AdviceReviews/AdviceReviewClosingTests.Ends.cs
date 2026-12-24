using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>R27 and R28: a line that a person adds, and the write that takes away what a reason is about.</summary>
public partial class AdviceReviewClosingTests
{
    private static readonly string[] WithoutTheAssignment = [ByHand, $"ScheduledReview {First}", $"ScheduledReview {Second}"];

    [TestCase(true)]
    [TestCase(false)]
    public async Task ANewLine_ClosesTheReasonsOfTheAssignment_WithARecommendationOrANoteAlone(bool withRecommendation)
    {
        var due = await DueAsync();

        await AssignmentAdviceHttp.LinkAsync(
                due.Token, due.Account, withRecommendation ? due.Recommendation : null, withRecommendation ? null : AssignmentAdviceHttp.Note)
            .ShouldBeAsync(HttpStatusCode.NoContent);

        (await ClosedAsync(due, "AdviceLinked", due.World.Adviser)).ShouldBe(["AssignedWithoutAdvice"]);
        (await OpenAsync(due)).ShouldBe(WithoutTheAssignment);
    }

    [Test]
    public async Task ALineThatIsRefused_ClosesNothing()
    {
        var due = await DueAsync();

        await AssignmentAdviceHttp.LinkAsync(due.Token, due.Account, Guid.NewGuid()).ShouldBeAsync(HttpStatusCode.BadRequest);

        (await OpenAsync(due)).Length.ShouldBe(4);
    }

    [Test]
    public async Task AWithdrawal_EndsTheReasonsAboutThatRecord_AndNoOther()
    {
        var due = await DueAsync();

        await AssignmentAdviceHttp.WithdrawAsync(due.Token, due.Customer, due.First);

        (await ClosedAsync(due, "Ended", due.World.Adviser)).ShouldBe([$"ScheduledReview {First}"]);
        (await OpenAsync(due)).ShouldBe([ByHand, "AssignedWithoutAdvice", $"ScheduledReview {Second}"]);
    }

    /// <summary>R7: advice that was given by mistake answered nothing, so what it closed is raised again while it holds. What a
    /// person raised is not.</summary>
    [Test]
    public async Task TheWithdrawalOfTheNewAdvice_BringsBackWhatItsGiveClosed_AtTheNextCheck_EachTime()
    {
        var due = await DueAsync();
        string[] open = ["AssignedWithoutAdvice", $"ScheduledReview {First}", $"ScheduledReview {Second}"];
        foreach (var rows in new[] { 5, 6 })
        {
            var (given, _) = await AssignmentAdviceHttp.GivenAsync(due.Token, due.Customer, "Keep", due.Account, null, replaces: due.First);
            await CheckAsync(due.Token, due.Customer);
            (await OpenAsync(due)).ShouldBe(["AssignedWithoutAdvice", $"ScheduledReview {Second}"]);

            await AssignmentAdviceHttp.WithdrawAsync(due.Token, due.Customer, given);
            await CheckAsync(due.Token, due.Customer);
            (await OpenAsync(due)).ShouldBe(open);

            await CheckAsync(due.Token, due.Customer);
            (await RowsAsync()).ShouldBe(rows);
        }
    }

    /// <summary>R7, R29: nothing closes such a reason while it holds, so a link that reads it again is a new fact.</summary>
    [Test]
    public async Task AnAccountOnAdviceThatIsNotInForceOnceMore_IsRaisedAgain()
    {
        var due = await DueAsync();
        await AssignmentAdviceHttp.LinkAsync(due.Token, due.Account, due.Recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        var (later, _) = await AssignmentAdviceHttp.GivenAsync(due.Token, due.Customer, "Keep", due.Account, null, replaces: due.First);
        await CheckAsync(due.Token, due.Customer);
        await AssignmentAdviceHttp.WithdrawAsync(due.Token, due.Customer, later);
        var reason = (await ReasonsAsync(due.Token, due.Customer, "status=Open"))
            .Single(item => AdviceHttp.TextOf(item, "kind") == "AdviceNotInForce");
        await CreatedAsync(await AdviceHttp.Send(
            HttpMethod.Post, DecisionsPath(due.Customer), due.Token,
            new { reasons = new[] { IdOf(reason) }, note = "The account follows the first record again." }));

        await AssignmentAdviceHttp.GivenAsync(due.Token, due.Customer, "Keep", due.Account, null, replaces: due.First);
        await CheckAsync(due.Token, due.Customer);

        (await OpenAsync(due)).ShouldContain($"AdviceNotInForce {First}");
    }

    /// <summary>R19: such a reason names a record and is about the assignment.</summary>
    [Test]
    public async Task AdviceThatIsNotInForce_StaysOpen_WhenItsRecordIsWithdrawn_AndEndsWithTheAssignment()
    {
        var due = await DueAsync();
        await AssignmentAdviceHttp.LinkAsync(due.Token, due.Account, due.Recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        var (later, _) = await AssignmentAdviceHttp.GivenAsync(due.Token, due.Customer, "Keep", due.Account, null, replaces: due.First);
        await CheckAsync(due.Token, due.Customer);
        string[] open = [$"AdviceNotInForce {First}", $"ScheduledReview {Second}"];
        (await OpenAsync(due)).ShouldBe(open);

        await AssignmentAdviceHttp.WithdrawAsync(due.Token, due.Customer, later);
        await AssignmentAdviceHttp.WithdrawAsync(due.Token, due.Customer, due.First);
        (await OpenAsync(due)).ShouldBe(open);

        await AdviceHttp.Send(HttpMethod.Delete, AssignmentAdviceHttp.PathOf(due.Account), due.Token).ShouldBeAsync(HttpStatusCode.NoContent);
        (await OpenAsync(due)).ShouldBe([$"ScheduledReview {Second}"]);
    }

    [Test]
    public async Task AnUnassign_EndsTheReasonsOfTheAssignment()
    {
        var due = await DueAsync();

        await AdviceHttp.Send(HttpMethod.Delete, AssignmentAdviceHttp.PathOf(due.Account), due.World.TenantAdmin.AccessToken)
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var end = await EndOfTheAssignmentAsync(due);
        IdOf(end.GetProperty("by")).ShouldNotBe(due.World.Adviser.PublicId);
    }

    [Test]
    public async Task TheAssignOfAnotherPortfolio_EndsTheReasonsOfTheAssignmentItReplaces()
    {
        var due = await DueAsync();
        var other = await AdviceHttp.PortfolioAsync(due.World.TenantAdmin.AccessToken, "Balanced model");

        await AssignmentAdviceHttp.AssignAsync(due.Token, due.Account, other).ShouldBeAsync(HttpStatusCode.OK);

        IdOf((await EndOfTheAssignmentAsync(due)).GetProperty("by")).ShouldBe(due.World.Adviser.PublicId);

        // R18: the new assignment is another fact.
        await CheckAsync(due.Token, due.Customer);
        (await OpenAsync(due)).ShouldContain("AssignedWithoutAdvice");
    }

    /// <summary>R28 with §6: a SystemAdmin, who has no Tenant, disables a portfolio too.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TheDisablingOfThePortfolio_EndsTheReasonsOfItsAssignments(bool bySystemAdmin)
    {
        var due = await DueAsync();
        var token = bySystemAdmin ? (await AccountHttp.SignInSystemAdmin()).AccessToken : due.World.TenantAdmin.AccessToken;
        var item = await AdviceHttp.ReadAsync(await AdviceHttp.Send(HttpMethod.Get, $"/portfolios/{due.Portfolio}", token));

        await AdviceHttp.Send(
                HttpMethod.Post, $"/portfolios/{due.Portfolio}/disable", token, new { rowVersion = AdviceHttp.RowVersionOf(item) })
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var by = (await EndOfTheAssignmentAsync(due)).GetProperty("by");
        by.GetProperty("id").ValueKind.ShouldBe(JsonValueKind.String);
        AdviceHttp.TextOf(by, "name").ShouldNotBeNullOrWhiteSpace();
        AdviceHttp.TextOf(by, "name").ShouldNotBe(AdviceHttp.TextOf(by, "id"));
    }

    /// <summary>What closed the one reason about the assignment, after the three others are seen to be open.</summary>
    private static async Task<JsonElement> EndOfTheAssignmentAsync(Due due)
    {
        (await OpenAsync(due)).ShouldBe(WithoutTheAssignment);
        var item = (await ReasonsAsync(due.Token, due.Customer, "status=Closed")).ShouldHaveSingleItem();
        AdviceHttp.TextOf(item, "kind").ShouldBe("AssignedWithoutAdvice");
        AdviceHttp.TextOf(item.GetProperty("closed"), "how").ShouldBe("Ended");
        return item.GetProperty("closed");
    }
}
