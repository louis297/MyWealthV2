using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R41, R42, R50 to R52: a Customer reads nothing of a review; no note reaches a log, a problem, an event
/// or the item of another resource, and nothing of it is in due diligence.</summary>
[Parallelizable]
public class AdviceReviewPrivacyTests : TestBase
{
    private const string ReasonNote = "SECRET: the customer sold their business to a cousin.";
    private const string DecisionNote = "SECRET: looked at the record and the goals, nothing changes.";

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static Task<HttpResponseMessage> DecideAsync(string? token, Guid customer, Guid[]? reasons, string note = DecisionNote) =>
        AdviceHttp.Send(HttpMethod.Post, DecisionsPath(customer), token, new { reasons, note });

    private static Task<int> OutboxAsync() =>
        AdviceHttp.InDatabaseAsync(db => db.OutboxMessages.IgnoreQueryFilters().CountAsync());

    /// <summary>Ned with a fact find that was kept by advice and written again, a risk profile, an account that follows the
    /// advice, an open reason and one that a decision closed.</summary>
    private static async Task<(NominatedWorld World, Guid Account, Guid Record)> ReviewedAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody());
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var account = await AdviceHttp.AccountAsync(world);
        var portfolio = await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20");
        await AdviceHttp.StatePurposeAsync(token, portfolio, "Growth");
        await AdviceHttp.FollowAsync(account, portfolio);
        var (record, recommendation) = await AssignmentAdviceHttp.GivenAsync(token, customer, "Keep", account, null);
        await AssignmentAdviceHttp.LinkAsync(token, account, recommendation).ShouldBeAsync(HttpStatusCode.NoContent);
        await FactFindHttp.SaveAsync(
            token, customer, FactFindHttp.FullBody(FactFindHttp.RowVersionOf(await FactFindHttp.GetAsync(token, customer))));
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);
        await CreatedAsync(await DecideAsync(token, customer, [await RaiseAsync(token, customer, ReasonNote)]));
        await RaiseAsync(token, customer, ReasonNote);
        (await ReviewAsync(token, customer)).GetProperty("reasons").GetArrayLength().ShouldBe(2);
        return (world, account, record);
    }

    private static void ShouldHoldNothing(string text, string? where = null)
    {
        foreach (var value in new[]
                 {
                     "SECRET", "adviceReview", "review", "RaisedByPerson", "FactFindChanged", "NoNewAdvice", "lastDecisionAt", "dueSince"
                 })
        {
            text.ShouldNotContain(value, Case.Insensitive, where);
        }
    }

    [Test]
    public async Task WritesThatSucceed_AndARunOfTheJob_LogTheCommandAndTheCustomer_AndNoNote_AndWriteNoOutboxRow()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await AssignmentAdviceHttp.GivenAsync(
            token, customer, "Assign", null, await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20"));
        var before = await OutboxAsync();
        Logs().Clear();

        var reason = await RaiseAsync(token, customer, ReasonNote);
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);
        await CreatedAsync(await DecideAsync(token, customer, [reason]));
        foreach (var path in new[] { Path(customer), ReasonsPath(customer), DecisionsPath(customer), Firm })
        {
            await GetAsync(token, path);
        }

        await using (var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<RunAdviceReviewChecks>().RunAsync()).Checked.ShouldBe(1);
        }

        var lines = Logs().Lines;
        foreach (var command in new[] { "RaiseAdviceReviewReasonCommand", "CheckAdviceReviewCommand", "DecideNoNewAdviceCommand" })
        {
            lines.ShouldContain(line => line.Contains(command) && line.Contains(customer.ToString()), command);
        }

        lines.ShouldAllBe(line => !line.Contains("SECRET"));
        (await OutboxAsync()).ShouldBe(before);
    }

    [Test]
    public async Task WritesThatFail_LogNoNote_AndTheirProblemsHoldNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        Logs().Clear();

        var responses = new[]
        {
            await AdviceHttp.Send(HttpMethod.Post, ReasonsPath(customer), token, new { note = ReasonNote.PadRight(1001, 'n') }),
            await AdviceHttp.Send(HttpMethod.Post, ReasonsPath(customer), token, new { note = ReasonNote, kind = "SECRET" }),
            await AdviceHttp.Send(HttpMethod.Post, ReasonsPath(world.OtherCustomer.PublicId), token, new { note = ReasonNote }),
            await DecideAsync(token, customer, [], DecisionNote.PadRight(2001, 'n')),
            await DecideAsync(token, customer, [Guid.NewGuid()]),
            await DecideAsync(token, customer, []),
            await DecideAsync(world.CustomerToken.AccessToken, customer, [])
        };

        responses.Select(response => (int)response.StatusCode).ShouldBe([400, 400, 404, 400, 400, 400, 403]);
        foreach (var response in responses)
        {
            (await response.Content.ReadAsStringAsync()).ShouldNotContain("SECRET");
        }

        Logs().Lines.ShouldNotBeEmpty();
        Logs().Lines.ShouldAllBe(line => !line.Contains("SECRET"));
    }

    [Test]
    public async Task ACustomer_ReadsNothingOfAReview_AndEveryRouteIs403ForThem()
    {
        var (world, account, record) = await ReviewedAsync();
        var customer = world.Customer.PublicId;
        var token = world.CustomerToken.AccessToken;

        foreach (var path in new[]
                 {
                     "/users/me/advice-records", $"/users/me/advice-records/{record}", "/users/me/fact-find", FactFindHttp.MyVersionPath(1),
                     "/users/me/risk-profile", "/accounts", $"/accounts/{account}", $"/accounts/{account}/portfolio"
                 })
        {
            ShouldHoldNothing((await GetAsync(token, path)).GetRawText(), path);
        }

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
                 {
                     (HttpMethod.Get, Path(customer), null),
                     (HttpMethod.Get, ReasonsPath(customer), null),
                     (HttpMethod.Post, ReasonsPath(customer), new { note = "Note." }),
                     (HttpMethod.Post, CheckPath(customer), new { }),
                     (HttpMethod.Get, DecisionsPath(customer), null),
                     (HttpMethod.Post, DecisionsPath(customer), new { reasons = Array.Empty<Guid>(), note = "Note." }),
                     (HttpMethod.Get, Firm, null)
                 })
        {
            await AdviceHttp.Send(method, path, token, body).ShouldBeAsync(HttpStatusCode.Forbidden, path);
        }
    }

    [Test]
    public async Task TheItemsOfOtherResources_CarryNothingOfAReview()
    {
        var (world, account, record) = await ReviewedAsync();
        var customer = world.Customer.PublicId;
        var admin = world.TenantAdmin.AccessToken;

        foreach (var path in new[]
                 {
                     "/users/customers", $"/users/customers/{customer}", $"/accounts/{account}", $"/accounts/{account}/portfolio",
                     AdviceHttp.Path(customer), AdviceHttp.Path(customer, record), "/advice-records", FactFindHttp.VersionPath(customer, 1)
                 })
        {
            var text = (await GetAsync(admin, path)).GetRawText();
            foreach (var value in new[] { "SECRET", "adviceReview", "RaisedByPerson", "FactFindChanged", "nextReviewOn", "lastReviewedOn", "dueSince" })
            {
                text.ShouldNotContain(value, Case.Insensitive, path);
            }
        }
    }

    /// <summary>R50: the two lists share a shape and nothing else.</summary>
    [Test]
    public async Task DueDiligence_AndItsFile_HoldNothingOfAReason_AndNeitherListHoldsALineOfTheOther()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DueDiligenceHttp.SaveAsync(admin, customer);
        await DueDiligenceFixture.ApproveAsync(customer);
        await CreatedAsync(await DecideAsync(admin, customer, [await RaiseAsync(admin, customer, ReasonNote)]));
        var ours = await RaiseAsync(admin, customer, ReasonNote);
        var theirs = await ReviewHttp.RaiseAsync(admin, customer, "The customer moved.");

        (await GetAsync(admin, DueDiligenceHttp.Path(customer))).GetRawText().ShouldNotContain("SECRET");
        (await FileHttp.PdfTextAsync(admin, customer)).ShouldNotContain("SECRET");
        IdsOf(await AdviceHttp.LinesAsync(admin, "/review-reasons")).ShouldBe([theirs]);
        IdsOf(await AdviceHttp.LinesAsync(admin, ReviewHttp.ReasonsPath(customer))).ShouldBe([theirs]);
        IdsOf(await AdviceHttp.LinesAsync(admin, Firm + "?status=Open")).ShouldBe([ours]);
    }
}
