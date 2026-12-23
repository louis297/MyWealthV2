using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R26 to R28: new advice, a new advice line and the end of what a reason is about close it, in the
/// transaction of that write.</summary>
[Parallelizable]
public partial class AdviceReviewClosingTests : TestBase
{
    private const string First = "First";
    private const string Second = "Second";

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly string LongAgo = Today.AddDays(-50).ToString("yyyy-MM-dd");

    /// <summary>Ned with two records whose review is due, an account that follows a portfolio on no advice, and a reason by hand:
    /// four open reasons.</summary>
    private sealed record Due(NominatedWorld World, Guid Account, Guid Portfolio, Guid First, Guid Recommendation, Guid Second)
    {
        public string Token => World.AdviserToken.AccessToken;

        public Guid Customer => World.Customer.PublicId;
    }

    private static async Task<Due> DueAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await AdviceReviewDb.SetAsync(world.Tenant, 1, null, AdviceReviewReasonKind.AssignedWithoutAdvice);
        var account = await AdviceHttp.AccountAsync(world);
        var portfolio = await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20");
        await AdviceHttp.FollowAsync(account, portfolio);
        var (first, recommendation) = await AssignmentAdviceHttp.GivenAsync(token, customer, "Keep", account, null, givenOn: LongAgo);
        var (second, _) = await AssignmentAdviceHttp.GivenAsync(token, customer, "Keep", account, null, givenOn: LongAgo);
        await CheckAsync(token, customer);
        await RaiseAsync(token, customer);
        var due = new Due(world, account, portfolio, first, recommendation, second);
        (await OpenAsync(due)).ShouldBe([ByHand, "AssignedWithoutAdvice", $"ScheduledReview {First}", $"ScheduledReview {Second}"]);
        return due;
    }

    private const string ByHand = "RaisedByPerson";

    private static Task CheckAsync(string token, Guid customer) =>
        AdviceHttp.Send(HttpMethod.Post, CheckPath(customer), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);

    /// <summary>The open reasons by kind, with which of the two records each is about, in the order of the text.</summary>
    private static async Task<string[]> OpenAsync(Due due) =>
        (await ReasonsAsync(due.Token, due.Customer, "status=Open")).Select(item => Text(due, item)).Order(StringComparer.Ordinal)
        .OrderByDescending(text => text == ByHand).ToArray();

    private static string Text(Due due, JsonElement item)
    {
        var kind = AdviceHttp.TextOf(item, "kind")!;
        if (item.GetProperty("adviceRecord") is not { ValueKind: JsonValueKind.Object } record)
        {
            return kind;
        }

        return IdOf(record) == due.First ? $"{kind} {First}" : IdOf(record) == due.Second ? $"{kind} {Second}" : $"{kind} other";
    }

    /// <summary>The closed reasons, after each is seen to name <paramref name="how"/>, <paramref name="by"/> and the record.</summary>
    private static async Task<string[]> ClosedAsync(Due due, string how, User by, Guid? record = null)
    {
        var closed = await ReasonsAsync(due.Token, due.Customer, "status=Closed");
        foreach (var item in closed)
        {
            var end = item.GetProperty("closed");
            AdviceHttp.TextOf(end, "how").ShouldBe(how);
            IdOf(end.GetProperty("by")).ShouldBe(by.PublicId);
            AdviceHttp.TextOf(end.GetProperty("by"), "name").ShouldBe(by.Name);
            end.GetProperty("at").GetDateTimeOffset().ShouldBeGreaterThanOrEqualTo(item.GetProperty("raisedAt").GetDateTimeOffset());
            end.GetProperty("decision").ValueKind.ShouldBe(JsonValueKind.Null);
            if (record is { } id)
            {
                AdviceHttp.Names(end.GetProperty("adviceRecord")).ShouldBe(["id", "title"]);
                IdOf(end.GetProperty("adviceRecord")).ShouldBe(id);
            }
            else
            {
                end.GetProperty("adviceRecord").ValueKind.ShouldBe(JsonValueKind.Null);
            }
        }

        return closed.Select(item => Text(due, item)).Order(StringComparer.Ordinal).OrderByDescending(text => text == ByHand).ToArray();
    }

    [Test]
    public async Task AGiveThatReplaces_ClosesTheReasonsAboutThatRecord_AndAboutTheCustomer_AndNoOther()
    {
        var due = await DueAsync();
        var other = await RaiseAsync(due.World.TenantAdmin.AccessToken, due.World.OtherCustomer.PublicId);

        var (given, _) = await AssignmentAdviceHttp.GivenAsync(due.Token, due.Customer, "Keep", due.Account, null, replaces: due.First);

        (await ClosedAsync(due, "NewAdvice", due.World.Adviser, given)).ShouldBe([ByHand, $"ScheduledReview {First}"]);
        (await OpenAsync(due)).ShouldBe(["AssignedWithoutAdvice", $"ScheduledReview {Second}"]);
        IdsOf(await ReasonsAsync(due.World.TenantAdmin.AccessToken, due.World.OtherCustomer.PublicId, "status=Open")).ShouldBe([other]);
        (await AdviceHttp.LinesAsync(due.Token, DecisionsPath(due.Customer))).ShouldBeEmpty();
    }

    [Test]
    public async Task AGiveThatReplacesNothing_ClosesTheReasonsAboutTheCustomerOnly()
    {
        var due = await DueAsync();

        var (given, _) = await AssignmentAdviceHttp.GivenAsync(due.Token, due.Customer, "Keep", due.Account, null);

        (await ClosedAsync(due, "NewAdvice", due.World.Adviser, given)).ShouldBe([ByHand]);
        (await OpenAsync(due)).ShouldBe(["AssignedWithoutAdvice", $"ScheduledReview {First}", $"ScheduledReview {Second}"]);
    }

    [Test]
    public async Task AGiveThatIsRefused_ClosesNothing()
    {
        var due = await DueAsync();
        var (prepared, _) = await AssignmentAdviceHttp.PreparedAsync(due.Token, due.Customer, "Keep", due.Account, null, due.First);

        var refused = await AdviceHttp.ActAsync(
            due.Token, due.Customer, prepared, "give", AdviceHttp.GiveBody(Today.AddDays(5).ToString("yyyy-MM-dd")));

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await OpenAsync(due)).Length.ShouldBe(4);
        (await ReasonsAsync(due.Token, due.Customer, "status=Closed")).ShouldBeEmpty();
    }
}
