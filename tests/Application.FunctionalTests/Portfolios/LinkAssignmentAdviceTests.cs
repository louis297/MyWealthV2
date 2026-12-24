using System.Net;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;
using static MyWealthV2.Application.FunctionalTests.Portfolios.AssignmentAdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Advice-assignments R1, R6, R7, R9, R10: a person names the advice of an assignment that exists.</summary>
[Parallelizable]
public class LinkAssignmentAdviceTests : TestBase
{
    [Test]
    public async Task ALine_IsAddedToTheActiveAssignment_AndTheLastOneIsTheLink()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var account = await AccountAsync(world);
        await FollowAsync(account, portfolio);
        var (_, recommendation) = await GivenAsync(token, world.Customer.PublicId, "Keep", account, null);
        (await StatusAsync(token, account)).ShouldBe("NoAdvice");
        var rows = await RowsAsync();

        await LinkAsync(token, account, recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        (await StatusAsync(token, account)).ShouldBe("Follows");

        // A note alone takes the link away; nothing is overwritten, proposed or assigned again.
        await LinkAsync(world.TenantAdmin.AccessToken, account, adviceNote: Note).ShouldBeAsync(HttpStatusCode.NoContent);
        var advice = (await PortfolioOfAsync(token, account)).Advice();
        TextOf(advice, "status").ShouldBe("NoAdvice");
        TextOf(advice, "note").ShouldBe(Note);
        TextOf(advice.GetProperty("linkedBy"), "name").ShouldNotBe(world.Adviser.Name);
        (await RowsAsync()).ShouldBe((rows.Assignments, rows.Lines + 2, rows.Rebalances));
    }

    [Test]
    public async Task ARecordThatIsReplacedOrWithdrawn_IsNotInForce_UntilTheAssignmentNamesTheNewAdvice()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var (record, recommendation) = await GivenAsync(token, customer, "Assign", null, portfolio);
        var account = await AccountAsync(world);
        await AssignAsync(token, account, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.OK);

        var review = await GivenAsync(token, customer, "Keep", account, null, replaces: record);
        var advice = (await PortfolioOfAsync(token, account)).Advice();
        TextOf(advice, "status").ShouldBe("NotInForce");
        advice.GetProperty("adviceRecord").GetProperty("replaced").GetBoolean().ShouldBeTrue();

        await LinkAsync(token, account, review.Recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        (await StatusAsync(token, account)).ShouldBe("Follows");

        await WithdrawAsync(token, customer, review.Record);
        advice = (await PortfolioOfAsync(token, account)).Advice();
        TextOf(advice, "status").ShouldBe("NotInForce");
        TextOf(advice.GetProperty("adviceRecord"), "status").ShouldBe("Withdrawn");
        advice.GetProperty("adviceRecord").GetProperty("replaced").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ALineOnTheWrongAccount_IsPutRightThere_AndTheOtherAccountThenNamesTheRecommendation()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var wrong = await AccountAsync(world);
        var right = await AccountAsync(world, name: "Holiday savings");
        await FollowAsync(wrong, portfolio);
        await FollowAsync(right, portfolio);
        var (_, recommendation) = await GivenAsync(token, customer, "Assign", null, portfolio);
        await LinkAsync(token, wrong, recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        await ShouldBeRefusedAsync(await LinkAsync(token, right, recommendation), "RecommendationId", HeldMessage);

        // A note alone on the account that holds it lets the recommendation go. The line that was wrong stays.
        await LinkAsync(token, wrong, adviceNote: Note).ShouldBeAsync(HttpStatusCode.NoContent);
        await LinkAsync(token, right, recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        (await StatusAsync(token, right)).ShouldBe("Follows");
        (await StatusAsync(token, wrong)).ShouldBe("NoAdvice");
        var lines = (await ReadAsync(await Send(HttpMethod.Get, $"{PathOf(wrong)}/assignments", token)))
            .EnumerateArray().Single().GetProperty("adviceLines").EnumerateArray().ToList();
        lines.Count.ShouldBe(2);
        lines[1].GetProperty("recommendationId").GetGuid().ShouldBe(recommendation);
        await ShouldBeRefusedAsync(await LinkAsync(token, wrong, recommendation), "RecommendationId", HeldMessage);

        // So does a line that names another recommendation.
        var (_, keep) = await GivenAsync(token, customer, "Keep", right, null);
        await LinkAsync(token, right, keep).ShouldBeAsync(HttpStatusCode.NoContent);
        await LinkAsync(token, wrong, recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        (await StatusAsync(token, wrong)).ShouldBe("Follows");
    }

    [Test]
    public async Task ARecommendationForANewAccount_IsNotNamedForAnAccountThatItsRecordHasARecommendationFor()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var growth = await PortfolioAsync(token, "Growth 80/20");
        var balanced = await PortfolioAsync(token, "Balanced model");
        var existing = await AccountAsync(world);
        var opened = await AccountAsync(world, name: "Holiday savings");
        await FollowAsync(existing, growth);
        await FollowAsync(opened, balanced);
        var recommendations = await GivenWithAsync(
            token, world.Customer.PublicId, Recommendation("Keep", existing), Recommendation("Assign", null, balanced));
        var (keep, forNew) = (recommendations[0], recommendations[1]);
        var rows = await RowsAsync();

        await ShouldBeRefusedAsync(await LinkAsync(token, existing, forNew), "RecommendationId", OwnRecommendationMessage);
        await ShouldBeRefusedAsync(
            await AssignAsync(token, existing, balanced, forNew), "RecommendationId", OwnRecommendationMessage);
        (await RowsAsync()).ShouldBe(rows);

        await LinkAsync(token, existing, keep).ShouldBeAsync(HttpStatusCode.NoContent);
        await LinkAsync(token, opened, forNew).ShouldBeAsync(HttpStatusCode.NoContent);
        (await StatusAsync(token, existing)).ShouldBe("Follows");
        (await StatusAsync(token, opened)).ShouldBe("Follows");

        // The record says what to do with the account, so this sentence comes before the one of an account that holds it.
        await ShouldBeRefusedAsync(await LinkAsync(token, existing, forNew), "RecommendationId", OwnRecommendationMessage);
    }

    [Test]
    public async Task ALineThatCannotBeAdded_IsRefusedAtItsField()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var account = await AccountAsync(world);
        await ShouldBeRefusedAsync(
            await LinkAsync(token, account, adviceNote: Note), "Assignment", "The account follows no portfolio.");
        await FollowAsync(account, portfolio);
        var elsewhere = await AccountAsync(world, name: "Holiday savings");
        var taken = await GivenAsync(token, world.Customer.PublicId, "Assign", null, portfolio);
        await AssignAsync(token, elsewhere, portfolio, taken.Recommendation).ShouldBeAsync(HttpStatusCode.OK);
        var lines = (await RowsAsync()).Lines;

        foreach (var note in new[] { null, "", "   " })
        {
            await ShouldBeRefusedAsync(
                await LinkAsync(token, account, adviceNote: note), "AdviceNote", "Name a recommendation or write an AdviceNote.");
        }

        await ShouldBeRefusedAsync(
            await LinkAsync(token, account, adviceNote: new string('a', 1001)),
            "AdviceNote",
            "AdviceNote must be at most 1000 characters.");
        await ShouldBeRefusedAsync(await LinkAsync(token, account, Guid.NewGuid()), "RecommendationId", RecommendationMessage);
        await ShouldBeRefusedAsync(await LinkAsync(token, account, taken.Recommendation), "RecommendationId", HeldMessage);

        await Send(HttpMethod.Post, $"{PathOf(account)}/advice", token, new { adviceNote = Note, accountId = account })
            .ShouldBeAsync(HttpStatusCode.BadRequest);
        (await RowsAsync()).Lines.ShouldBe(lines);
    }

    [Test]
    public async Task OnlyAPersonWhoManagesAdvice_AddsALine_AndOnlyOnAnAccountOfTheirScope()
    {
        var world = await NominatedWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var admin = world.TenantAdmin.AccessToken;
        var portfolio = await PortfolioAsync(admin, "Growth 80/20");
        var account = await AccountAsync(world);
        await FollowAsync(account, portfolio);
        var otherAdvisers = await AccountAsync(world, world.OtherCustomer);
        await FollowAsync(otherAdvisers, portfolio);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await Accounts.AccountHttp.SignInSystemAdmin()).AccessToken;

        await LinkAsync(null!, account, adviceNote: Note).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { officer, system, world.CustomerToken.AccessToken })
        {
            await LinkAsync(token, account, adviceNote: Note).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        await LinkAsync(world.AdviserToken.AccessToken, otherAdvisers, adviceNote: Note).ShouldBeAsync(HttpStatusCode.NotFound);
        await LinkAsync(other.TenantAdmin.AccessToken, account, adviceNote: Note).ShouldBeAsync(HttpStatusCode.NotFound);
        await LinkAsync(admin, Guid.NewGuid(), adviceNote: Note).ShouldBeAsync(HttpStatusCode.NotFound);
        (await RowsAsync()).Lines.ShouldBe(0);
    }
}
