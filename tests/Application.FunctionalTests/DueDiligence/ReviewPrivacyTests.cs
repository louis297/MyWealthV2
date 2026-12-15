using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R41, R43, R44: a Customer reads nothing of a review; no note reaches a log, an event or
/// another item.</summary>
[Parallelizable]
public class ReviewPrivacyTests : TestBase
{
    private const string ReasonNote = "Sample note: the customer sold their business to a cousin.";

    private const string DecisionNote = "Sample note: looked at the record and the account, nothing changes.";

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static async Task<NominatedWorld> ApprovedWorldAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        return world;
    }

    private static async Task<int> OutboxCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.OutboxMessages.IgnoreQueryFilters().CountAsync();
    }

    private static void ShouldHoldNoNote(IEnumerable<string> lines)
    {
        lines.ShouldAllBe(line => !line.Contains("Sample note"));
        lines.ShouldAllBe(line => !line.Contains("qqqq"));
    }

    [Test]
    public async Task WritesThatSucceed_AndARunOfTheJob_LogTheCommandAndTheCustomer_AndNoNote_AndWriteNoOutboxRow()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var before = await OutboxCountAsync();
        Logs().Clear();

        var reason = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, ReasonNote);
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);
        var decided = await DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), world.TenantAdmin.AccessToken,
            new { reasons = new[] { reason }, note = DecisionNote });
        decided.StatusCode.ShouldBe(HttpStatusCode.Created, await decided.Content.ReadAsStringAsync());
        await ReviewHttp.GetJsonAsync(world.TenantAdmin.AccessToken, ReviewHttp.DecisionsPath(customer));
        await ReviewHttp.GetJsonAsync(world.TenantAdmin.AccessToken, ReviewHttp.ReasonsPath(customer));
        await using (var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<RunReviewChecks>().RunAsync();
        }

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("RaiseReviewReasonCommand") && line.Contains(customer.ToString()));
        lines.ShouldContain(line => line.Contains("DecideNoUpdateCommand") && line.Contains(customer.ToString()));
        ShouldHoldNoNote(lines);
        (await OutboxCountAsync()).ShouldBe(before);
    }

    [Test]
    public async Task WritesThatFail_LogNoNote()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        Logs().Clear();

        (await ReviewHttp.RaiseResponseAsync(world.AdviserToken.AccessToken, customer, new string('q', 1001))).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), world.TenantAdmin.AccessToken,
                new { reasons = new[] { Guid.NewGuid() }, note = DecisionNote }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), world.AdviserToken.AccessToken,
                new { reasons = new[] { Guid.NewGuid() }, note = DecisionNote }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoNote(lines);
    }

    [Test]
    public async Task ACustomer_ReadsNothingOfAReview_AndEveryRouteIs403ForThem()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var open = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, ReasonNote);
        var closed = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, ReasonNote);
        (await DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), world.TenantAdmin.AccessToken,
            new { reasons = new[] { closed }, note = DecisionNote })).StatusCode.ShouldBe(HttpStatusCode.Created);
        open.ShouldNotBe(Guid.Empty);
        var token = world.CustomerToken.AccessToken;

        var mine = await DueDiligenceHttp.GetMineAsync(token);

        mine.GetProperty("status").GetString().ShouldBe("Approved");
        foreach (var value in new[] { "review", "reason", "due", "Sample note", "RaisedByPerson", "NoUpdate" })
        {
            mine.GetRawText().ShouldNotContain(value, Case.Insensitive);
        }

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
                 {
                     (HttpMethod.Get, ReviewHttp.Path(customer), null),
                     (HttpMethod.Get, ReviewHttp.ReasonsPath(customer), null),
                     (HttpMethod.Post, ReviewHttp.ReasonsPath(customer), new { note = "Note." }),
                     (HttpMethod.Post, ReviewHttp.CheckPath(customer), new { }),
                     (HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), new { reasons = new[] { open }, note = "Note." }),
                     (HttpMethod.Get, ReviewHttp.DecisionsPath(customer), null),
                     (HttpMethod.Get, "/review-reasons", null)
                 })
        {
            (await DueDiligenceHttp.Send(method, path, token, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
        }
    }

    [Test]
    public async Task TheCustomerItem_CarriesNoReasonDateOrNote()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, ReasonNote);

        var item = (await ReviewHttp.GetJsonAsync(world.TenantAdmin.AccessToken, $"/users/customers/{customer}")).GetRawText();

        foreach (var value in new[] { "Sample note", "RaisedByPerson", "dueSince", "nextReviewOn", "lastReviewedAt" })
        {
            item.ShouldNotContain(value);
        }
    }
}
