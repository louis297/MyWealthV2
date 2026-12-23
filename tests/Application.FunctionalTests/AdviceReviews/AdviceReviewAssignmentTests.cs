using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R16 to R19: the check of the assignments of a Customer, by the advice link of each.</summary>
[Parallelizable]
public partial class AdviceReviewAssignmentTests : TestBase
{
    private const string Growth = "Growth 80/20";

    /// <summary>An account of the Customer that follows a portfolio of the firm; no advice line yet.</summary>
    private static async Task<(NominatedWorld World, Guid Account, Guid Portfolio)> FollowingAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var account = await AdviceHttp.AccountAsync(world);
        var portfolio = await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, Growth);
        await AdviceHttp.FollowAsync(account, portfolio);
        return (world, account, portfolio);
    }

    private static Task LinkAsync(NominatedWorld world, Guid account, Guid? recommendation = null, string? note = null) =>
        AssignmentAdviceHttp.LinkAsync(world.AdviserToken.AccessToken, account, recommendation, note)
            .ShouldBeAsync(HttpStatusCode.NoContent);

    private static Task<(Guid Record, Guid Recommendation)> KeepAsync(
        NominatedWorld world, Guid account, string? outcome = null, Guid? replaces = null) =>
        AssignmentAdviceHttp.GivenAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, "Keep", account, null, outcome, replaces);

    /// <summary>Has the Customer checked by their Adviser and returns every open reason, the oldest first.</summary>
    private static async Task<JsonElement[]> FoundAsync(NominatedWorld world)
    {
        var token = world.AdviserToken.AccessToken;
        await AdviceHttp.Send(HttpMethod.Post, CheckPath(world.Customer.PublicId), token, new { }).ShouldBeAsync(HttpStatusCode.NoContent);
        return (await ReviewAsync(token, world.Customer.PublicId)).GetProperty("reasons").EnumerateArray().ToArray();
    }

    private static string DetailOf(JsonElement item) => item.GetProperty("detail").GetRawText();

    private static string PortfolioJson(Guid portfolio, string name = Growth) =>
        $$"""{"id":"{{portfolio}}","name":"{{name}}"}""";

    [Test]
    public async Task AnAssignmentWithNoLine_IsAReason_OnlyWhileTheFirmNamesIt_AndOnce()
    {
        var (world, account, portfolio) = await FollowingAsync();
        (await FoundAsync(world)).ShouldBeEmpty();

        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, AdviceReviewReasonKind.AssignedWithoutAdvice);
        var item = (await FoundAsync(world)).ShouldHaveSingleItem();

        AdviceHttp.TextOf(item, "kind").ShouldBe("AssignedWithoutAdvice");
        item.GetProperty("adviceRecord").ValueKind.ShouldBe(JsonValueKind.Null);
        AdviceHttp.Names(item.GetProperty("account")).ShouldBe(["id", "name"]);
        IdOf(item.GetProperty("account")).ShouldBe(account);
        AdviceHttp.TextOf(item.GetProperty("account"), "name").ShouldBe("Long-term savings");
        DetailOf(item).ShouldBe($$"""{"portfolio":{{PortfolioJson(portfolio)}}}""");
        (await FoundAsync(world)).Length.ShouldBe(1);
    }

    [Test]
    public async Task AnAssignmentWhoseLineIsANote_IsNoReason()
    {
        var (world, account, _) = await FollowingAsync();
        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, [.. Domain.AdviceReviews.AdviceReviewSettings.NamedKinds]);
        await LinkAsync(world, account, note: AssignmentAdviceHttp.Note);

        (await FoundAsync(world)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnAssignmentOnAdviceThatWasReplaced_IsAReason_AboutTheAccount_ThatNamesTheEarlierRecord()
    {
        var (world, account, portfolio) = await FollowingAsync();
        await AdviceReviewDb.SetAsync(world.Tenant, null, null);
        var (first, recommendation) = await KeepAsync(world, account);
        await LinkAsync(world, account, recommendation);
        (await FoundAsync(world)).ShouldBeEmpty();

        await KeepAsync(world, account, replaces: first);
        var item = (await FoundAsync(world)).ShouldHaveSingleItem();

        AdviceHttp.TextOf(item, "kind").ShouldBe("AdviceNotInForce");
        IdOf(item.GetProperty("account")).ShouldBe(account);
        IdOf(item.GetProperty("adviceRecord")).ShouldBe(first);
        DetailOf(item).ShouldBe($$"""{"portfolio":{{PortfolioJson(portfolio)}}}""");
        (await FoundAsync(world)).Length.ShouldBe(1);
    }

    [Test]
    public async Task AnAssignmentOnAdviceThatWasWithdrawn_IsAReason()
    {
        var (world, account, _) = await FollowingAsync();
        await AdviceReviewDb.SetAsync(world.Tenant, null, null);
        var (record, recommendation) = await KeepAsync(world, account);
        await LinkAsync(world, account, recommendation);
        await AssignmentAdviceHttp.WithdrawAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, record);

        var item = (await FoundAsync(world)).ShouldHaveSingleItem();

        AdviceHttp.TextOf(item, "kind").ShouldBe("AdviceNotInForce");
        IdOf(item.GetProperty("adviceRecord")).ShouldBe(record);
    }

    [Test]
    public async Task AnAssignmentThatWasRemoved_IsNoReason()
    {
        var (world, account, _) = await FollowingAsync();
        await AdviceReviewDb.SetAsync(world.Tenant, 12, 36, AdviceReviewReasonKind.AssignedWithoutAdvice);
        await AdviceHttp.Send(HttpMethod.Delete, AssignmentAdviceHttp.PathOf(account), world.AdviserToken.AccessToken)
            .ShouldBeAsync(HttpStatusCode.NoContent);

        (await FoundAsync(world)).ShouldBeEmpty();
    }
}
