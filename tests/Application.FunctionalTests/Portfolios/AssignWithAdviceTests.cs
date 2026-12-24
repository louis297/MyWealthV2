using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;
using static MyWealthV2.Application.FunctionalTests.Portfolios.AssignmentAdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Advice-assignments R1, R2, R5 to R8, R10, R18, R20: an assignment that names the advice it follows.</summary>
[Parallelizable]
public class AssignWithAdviceTests : TestBase
{
    [Test]
    public async Task AnAssignWithThePortfolioAlone_AnswersAsBefore_AndReadsNoAdvice()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var account = await AccountAsync(world);
        var portfolio = await PortfolioAsync(token, "Growth 80/20");

        var answer = await ReadAsync(await AssignAsync(token, account, portfolio));

        Names(answer).ShouldBe(["status", "rebalanceId"]);
        TextOf(answer, "status").ShouldBe("NoChange");
        var item = await PortfolioOfAsync(token, account);
        Names(item).ShouldBe(
            ["accountId", "portfolioId", "status", "assignmentId", "assignedAt", "rebalance", "advice"], ignoreOrder: true);
        item.GetProperty("assignmentId").GetGuid().ShouldNotBe(Guid.Empty);
        item.GetProperty("assignedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        item.Advice().GetRawText().ShouldBe(
            """{"status":"NoAdvice","recommendation":null,"adviceRecord":null,"note":null,"linkedBy":null,"linkedAt":null}""");
    }

    [Test]
    public async Task AnAssignOfTheRecommendation_Follows_WithTheRecordItsDecisionAndWhoNamedIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var (record, recommendation) = await GivenAsync(token, world.Customer.PublicId, "Assign", null, portfolio, "Accepted");
        var account = await AccountAsync(world);

        TextOf(await ReadAsync(await AssignAsync(token, account, portfolio, recommendation)), "status").ShouldBe("NoChange");

        var advice = (await PortfolioOfAsync(world.TenantAdmin.AccessToken, account)).Advice();
        TextOf(advice, "status").ShouldBe("Follows");
        var named = advice.GetProperty("recommendation");
        named.GetProperty("id").GetGuid().ShouldBe(recommendation);
        TextOf(named, "action").ShouldBe("Assign");
        named.GetProperty("portfolio").GetRawText().ShouldBe($$"""{"id":"{{portfolio}}","name":"Growth 80/20"}""");
        var linked = advice.GetProperty("adviceRecord");
        Names(linked).ShouldBe(["id", "title", "givenOn", "status", "replaced", "decision"]);
        linked.GetProperty("id").GetGuid().ShouldBe(record);
        TextOf(linked, "title").ShouldBe(Title);
        TextOf(linked, "givenOn").ShouldBe(DateTime.UtcNow.ToString("yyyy-MM-dd"));
        TextOf(linked, "status").ShouldBe("Given");
        linked.GetProperty("replaced").GetBoolean().ShouldBeFalse();
        TextOf(linked, "decision").ShouldBe("Accepted");
        TextOf(advice, "note").ShouldBeNull();
        advice.GetProperty("linkedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        TextOf(advice.GetProperty("linkedBy"), "name").ShouldBe(world.Adviser.Name);
        advice.GetProperty("linkedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
    }

    [Test]
    public async Task ANoteAlone_IsNoAdvice_AndARecommendationOfAnotherPortfolioOrARemove_Differs()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var growth = await PortfolioAsync(token, "Growth 80/20");
        var balanced = await PortfolioAsync(token, "Balanced model");
        var account = await AccountAsync(world);

        await AssignAsync(token, account, growth, adviceNote: $"  {Note} ").ShouldBeAsync(HttpStatusCode.OK);
        var advice = (await PortfolioOfAsync(token, account)).Advice();
        TextOf(advice, "status").ShouldBe("NoAdvice");
        TextOf(advice, "note").ShouldBe(Note);
        TextOf(advice.GetProperty("linkedBy"), "name").ShouldBe(world.Adviser.Name);

        var (_, keep) = await GivenAsync(token, customer, "Keep", account, null);
        await AssignAsync(token, account, balanced, keep, "They want less risk.").ShouldBeAsync(HttpStatusCode.OK);
        advice = (await PortfolioOfAsync(token, account)).Advice();
        TextOf(advice, "status").ShouldBe("Differs");
        TextOf(advice.GetProperty("recommendation").GetProperty("portfolio"), "name").ShouldBe("Growth 80/20");
        TextOf(advice, "note").ShouldBe("They want less risk.");

        var (_, remove) = await GivenAsync(token, customer, "Remove", account, null);
        await AssignAsync(token, account, growth, remove).ShouldBeAsync(HttpStatusCode.OK);
        advice = (await PortfolioOfAsync(token, account)).Advice();
        TextOf(advice, "status").ShouldBe("Differs");
        advice.GetProperty("recommendation").GetProperty("portfolio").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ARecommendationThatCannotBeNamed_IsRefusedInOneWay_AndNothingIsWritten()
    {
        var world = await NominatedWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var growth = await PortfolioAsync(admin, "Growth 80/20");
        var balanced = await PortfolioAsync(admin, "Balanced model");
        var account = await AccountAsync(world);
        var second = await AccountAsync(world, name: "Holiday savings");
        await AssignAsync(admin, account, growth).ShouldBeAsync(HttpStatusCode.OK);
        var before = await PortfolioOfAsync(admin, account);

        var withdrawn = await GivenAsync(admin, customer, "Assign", null, balanced);
        await WithdrawAsync(admin, customer, withdrawn.Record);
        var replaced = await GivenAsync(admin, customer, "Assign", null, balanced);
        await GivenAsync(admin, customer, "Assign", null, growth, replaces: replaced.Record);
        var otherPortfolio = await PortfolioAsync(other.TenantAdmin.AccessToken, "Theirs");
        var refused = new Dictionary<string, Guid>
        {
            ["an unknown id"] = Guid.NewGuid(),
            ["of another Customer"] =
                (await GivenAsync(admin, world.OtherCustomer.PublicId, "Assign", null, balanced)).Recommendation,
            ["in preparation"] = (await PreparedAsync(admin, customer, "Assign", null, balanced)).Recommendation,
            ["withdrawn"] = withdrawn.Recommendation,
            ["replaced"] = replaced.Recommendation,
            ["of another account"] = (await GivenAsync(admin, customer, "Assign", second, balanced)).Recommendation,
            ["of another Tenant"] = (await GivenAsync(
                other.TenantAdmin.AccessToken, other.Customer.PublicId, "Assign", null, otherPortfolio)).Recommendation
        };
        var rows = await RowsAsync();

        foreach (var (why, recommendation) in refused)
        {
            await ShouldBeRefusedAsync(
                await AssignAsync(admin, account, balanced, recommendation), "RecommendationId", RecommendationMessage);
            (await RowsAsync()).ShouldBe(rows, why);
        }

        (await PortfolioOfAsync(admin, account)).GetRawText().ShouldBe(before.GetRawText());
    }

    [Test]
    public async Task ARecommendationForANewAccount_ServesOneAccountAtATime()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var (record, recommendation) = await GivenAsync(token, world.Customer.PublicId, "Assign", null, portfolio);
        var first = await AccountAsync(world);
        var second = await AccountAsync(world, name: "Holiday savings");
        await AssignAsync(token, first, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.OK);

        await ShouldBeRefusedAsync(await AssignAsync(token, second, portfolio, recommendation), "RecommendationId", HeldMessage);

        // An assignment that ended holds nothing: the other account names the recommendation, and holds it from then.
        await Send(HttpMethod.Delete, PathOf(first), token).ShouldBeAsync(HttpStatusCode.NoContent);
        await AssignAsync(token, second, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.OK);
        (await StatusAsync(token, second)).ShouldBe("Follows");
        await ShouldBeRefusedAsync(await AssignAsync(token, first, portfolio, recommendation), "RecommendationId", HeldMessage);

        // A recommendation that R6 refuses is refused in its one way, whoever holds it.
        await WithdrawAsync(token, world.Customer.PublicId, record);
        await ShouldBeRefusedAsync(
            await AssignAsync(token, first, portfolio, recommendation), "RecommendationId", RecommendationMessage);
    }

    [Test]
    public async Task TwoAccountsThatNameOneRecommendationForANewAccountAtOnce_LeaveItToOneOfThem()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var (_, recommendation) = await GivenAsync(token, world.Customer.PublicId, "Assign", null, portfolio);
        var accounts = new[] { await AccountAsync(world), await AccountAsync(world, name: "Holiday savings") };

        var answers = await Task.WhenAll(accounts.Select(account => AssignAsync(token, account, portfolio, recommendation)));

        answers.Count(answer => answer.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        await ShouldBeRefusedAsync(
            answers.Single(answer => answer.StatusCode != HttpStatusCode.OK), "RecommendationId", HeldMessage);
    }

    [Test]
    public async Task NamingAdvice_TakesItsPermission_AfterTheAccount_AndBeforeTheChecksOfToday()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var portfolio = await PortfolioAsync(world.AdviserToken.AccessToken, "Growth 80/20");
        var account = await AccountAsync(world);
        var external = await AccountHttp.OpenAccountAsync(
            world.TenantAdmin.AccessToken, world.Customer.PublicId, "Bank", "Brokerage", "NZD", "External");

        await AssignAsync(system, account, portfolio, Guid.NewGuid()).ShouldBeAsync(HttpStatusCode.Forbidden);
        await AssignAsync(system, account, portfolio, adviceNote: Note).ShouldBeAsync(HttpStatusCode.Forbidden);
        await AssignAsync(system, external, portfolio, adviceNote: Note).ShouldBeAsync(HttpStatusCode.Forbidden);
        await AssignAsync(system, Guid.NewGuid(), portfolio, adviceNote: Note).ShouldBeAsync(HttpStatusCode.NotFound);
        (await RowsAsync()).Assignments.ShouldBe(0);

        // A SystemAdmin still assigns without advice, and reads none.
        await AssignAsync(system, account, portfolio).ShouldBeAsync(HttpStatusCode.OK);
        Names(await PortfolioOfAsync(system, account)).ShouldNotContain("advice");
    }

    [Test]
    public async Task AccountsOutsideTheScope_Are404_AndANoteThatIsTooLong_Is400()
    {
        var world = await NominatedWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var token = world.AdviserToken.AccessToken;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var (_, recommendation) = await GivenAsync(token, world.Customer.PublicId, "Assign", null, portfolio);
        var otherAdvisers = await AccountAsync(world, world.OtherCustomer);
        var otherTenants = await AccountAsync(other);

        await AssignAsync(token, otherAdvisers, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.NotFound);
        await AssignAsync(token, otherTenants, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.NotFound);
        await ShouldBeRefusedAsync(
            await AssignAsync(token, await AccountAsync(world), portfolio, adviceNote: new string('a', 1001)),
            "AdviceNote",
            "AdviceNote must be at most 1000 characters.");
        (await RowsAsync()).Assignments.ShouldBe(0);
    }

    [Test]
    public async Task APlanThatFails_LeavesTheAssignmentActive_WithItsLine()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var unpriced = await CustodialHttp.CreateInstrumentAsync(token, "NOPRICE", "NZD", price: null);
        var portfolio = await CustodialHttp.ReadIdAsync(await Send(HttpMethod.Post, "/portfolios", token, new
        {
            name = "No price",
            baseCurrency = "NZD",
            cashResidualPercent = 0m,
            minimumTrade = 1m,
            lines = new[] { new { instrumentId = unpriced, targetWeight = 100m } }
        }));
        var (_, recommendation) = await GivenAsync(token, world.Customer.PublicId, "Assign", null, portfolio);
        var account = await AccountAsync(world);
        await CustodialHttp.FundAsync(world.TenantAdmin.AccessToken, account, 1000m).ShouldBeAsync(HttpStatusCode.Created);

        await AssignAsync(token, account, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.BadRequest);

        var item = await PortfolioOfAsync(token, account);
        TextOf(item.GetProperty("rebalance"), "status").ShouldBe("Failed");
        TextOf(item.Advice(), "status").ShouldBe("Follows");
    }

    [Test]
    public async Task TheCustomer_ReadsTheRecordThePortfolioFollows_AndNullInEveryOtherCase()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var growth = await PortfolioAsync(token, "Growth 80/20");
        var balanced = await PortfolioAsync(token, "Balanced model");
        var (record, recommendation) = await GivenAsync(token, customer, "Assign", null, growth, "Accepted");
        var followed = await AccountAsync(world);
        await AssignAsync(token, followed, growth, recommendation, "Only for the firm.").ShouldBeAsync(HttpStatusCode.OK);

        var item = await PortfolioOfAsync(world.CustomerToken.AccessToken, followed);
        Names(item).ShouldBe(
            ["accountId", "portfolioId", "status", "assignmentId", "assignedAt", "rebalance", "advice"], ignoreOrder: true);
        item.Advice().GetRawText().ShouldBe(
            $$$"""{"portfolio":{"name":"Growth 80/20"},"adviceRecord":{"id":"{{{record}}}","title":"{{{Title}}}","givenOn":"{{{DateTime.UtcNow:yyyy-MM-dd}}}"}}""");

        var noted = await AccountAsync(world, name: "Noted");
        await AssignAsync(token, noted, growth, adviceNote: Note).ShouldBeAsync(HttpStatusCode.OK);
        var silent = await AccountAsync(world, name: "Silent");
        await AssignAsync(token, silent, growth).ShouldBeAsync(HttpStatusCode.OK);
        var differs = await AccountAsync(world, name: "Differs");
        var another = await GivenAsync(token, customer, "Assign", null, growth);
        await AssignAsync(token, differs, balanced, another.Recommendation).ShouldBeAsync(HttpStatusCode.OK);
        foreach (var account in new[] { noted, silent, differs })
        {
            await ShouldReadNullAsync(account);
        }

        // A later record in the place of the one it follows, and then neither in force.
        var later = await GivenAsync(token, customer, "Keep", followed, null, replaces: record);
        await ShouldReadNullAsync(followed);
        await WithdrawAsync(token, customer, later.Record);
        (await PortfolioOfAsync(world.CustomerToken.AccessToken, followed)).Advice().ValueKind
            .ShouldBe(JsonValueKind.Object, "the earlier record is in force again");
        await WithdrawAsync(token, customer, record);
        await ShouldReadNullAsync(followed);

        async Task ShouldReadNullAsync(Guid account) =>
            (await PortfolioOfAsync(world.CustomerToken.AccessToken, account)).Advice().ValueKind
                .ShouldBe(JsonValueKind.Null);
    }
}
