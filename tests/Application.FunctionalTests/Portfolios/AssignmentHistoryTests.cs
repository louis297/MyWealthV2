using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;
using static MyWealthV2.Application.FunctionalTests.Portfolios.AssignmentAdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Advice-assignments R1, R16, R17, R19: the assignments an account has and had.</summary>
[Parallelizable]
public class AssignmentHistoryTests : TestBase
{
    [Test]
    public async Task EachAssignment_IsListed_TheActiveOneFirst_WithHowTheOthersEnded()
    {
        var world = await NominatedWorld.CreateAsync();
        var adviser = world.AdviserToken.AccessToken;
        var admin = world.TenantAdmin.AccessToken;
        var growth = await PortfolioAsync(admin, "Growth 80/20");
        var balanced = await PortfolioAsync(admin, "Balanced model");
        var closing = await PortfolioAsync(admin, "Closing model");
        var account = await AccountAsync(world);
        (await HistoryAsync(adviser, account)).ShouldBeEmpty();

        await AssignAsync(adviser, account, growth).ShouldBeAsync(HttpStatusCode.OK);
        await AssignAsync(admin, account, closing).ShouldBeAsync(HttpStatusCode.OK);
        var closingItem = await ReadAsync(await Send(HttpMethod.Get, $"/portfolios/{closing}", admin));
        await Send(HttpMethod.Post, $"/portfolios/{closing}/disable", admin, new { rowVersion = RowVersionOf(closingItem) })
            .ShouldBeAsync(HttpStatusCode.NoContent);
        await AssignAsync(adviser, account, growth).ShouldBeAsync(HttpStatusCode.OK);
        await Send(HttpMethod.Delete, PathOf(account), adviser).ShouldBeAsync(HttpStatusCode.NoContent);
        await AssignAsync(adviser, account, balanced).ShouldBeAsync(HttpStatusCode.OK);

        var history = await HistoryAsync(adviser, account);
        history.Select(row => TextOf(row.GetProperty("portfolio"), "name"))
            .ShouldBe(["Balanced model", "Growth 80/20", "Closing model", "Growth 80/20"]);
        history.Select(row => TextOf(row, "status")).ShouldBe(["Active", "Removed", "Removed", "Removed"]);
        Names(history[0]).ShouldBe(
            ["id", "portfolio", "status", "assignedAt", "assignedBy", "removed", "advice", "adviceLines"]);
        history[0].GetProperty("id").GetGuid()
            .ShouldBe((await PortfolioOfAsync(adviser, account)).GetProperty("assignmentId").GetGuid());
        history[0].GetProperty("assignedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        TextOf(history[0].GetProperty("assignedBy"), "name").ShouldBe(world.Adviser.Name);
        history[0].GetProperty("removed").ValueKind.ShouldBe(JsonValueKind.Null);
        history.Skip(1).Select(row => TextOf(row.GetProperty("removed"), "kind"))
            .ShouldBe(["Unassigned", "PortfolioDisabled", "Replaced"]);
        var byAdviser = history[1].GetProperty("removed");
        byAdviser.GetProperty("by").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        byAdviser.GetProperty("at").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        foreach (var row in history.Skip(2))
        {
            row.GetProperty("removed").GetProperty("by").GetProperty("id").GetGuid().ShouldNotBe(world.Adviser.PublicId);
        }

        history[3].GetProperty("removed").GetProperty("at").GetDateTimeOffset()
            .ShouldBe(history[2].GetProperty("assignedAt").GetDateTimeOffset(), "one request replaced it");
    }

    [Test]
    public async Task TheAdviceOfEachAssignment_IsListed_WithItsLinesTheLatestFirst()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var growth = await PortfolioAsync(token, "Growth 80/20");
        var balanced = await PortfolioAsync(token, "Balanced model");
        var (record, recommendation) = await GivenAsync(token, customer, "Assign", null, growth);
        var account = await AccountAsync(world);
        await AssignAsync(token, account, growth, recommendation).ShouldBeAsync(HttpStatusCode.OK);
        await LinkAsync(token, account, recommendation, "Said again.").ShouldBeAsync(HttpStatusCode.NoContent);
        await AssignAsync(token, account, balanced, adviceNote: Note).ShouldBeAsync(HttpStatusCode.OK);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        var history = await HistoryAsync(officer, account);

        history.Select(row => TextOf(row.Advice(), "status")).ShouldBe(["NoAdvice", "Follows"]);
        var note = history[0].GetProperty("adviceLines").EnumerateArray().ShouldHaveSingleItem();
        note.GetProperty("recommendationId").ValueKind.ShouldBe(JsonValueKind.Null);
        note.GetProperty("adviceRecord").ValueKind.ShouldBe(JsonValueKind.Null);
        TextOf(note, "note").ShouldBe(Note);
        var lines = history[1].GetProperty("adviceLines").EnumerateArray().ToArray();
        lines.Select(line => TextOf(line, "note")).ShouldBe(["Said again.", null]);
        foreach (var line in lines)
        {
            Names(line).ShouldBe(["recommendationId", "adviceRecord", "note", "linkedBy", "linkedAt"]);
            line.GetProperty("recommendationId").GetGuid().ShouldBe(recommendation);
            line.GetProperty("adviceRecord").GetRawText().ShouldBe($$"""{"id":"{{record}}","title":"{{Title}}"}""");
            TextOf(line.GetProperty("linkedBy"), "name").ShouldBe(world.Adviser.Name);
        }
    }

    [Test]
    public async Task AnAssignmentRemovedBeforeItWasKept_HasNoDayNoPersonAndNoKind()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var account = await AccountAsync(world);
        await FollowAsync(account, await PortfolioAsync(token, "Growth 80/20"));
        await InDatabaseAsync(async db =>
        {
            var id = (await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == account)).Id;
            await db.Database.ExecuteSqlAsync($"UPDATE [AccountPortfolioAssignments] SET [Status] = 1 WHERE [AccountId] = {id}");
        });

        var row = (await HistoryAsync(token, account)).ShouldHaveSingleItem();

        TextOf(row, "status").ShouldBe("Removed");
        row.GetProperty("assignedBy").ValueKind.ShouldBe(JsonValueKind.Null, "it was assigned by no person of the platform");
        row.GetProperty("removed").GetRawText().ShouldBe("""{"at":null,"by":null,"kind":null}""");
    }

    [Test]
    public async Task TheHistory_IsReadByThePeopleOfTheFirm_InTheirScope()
    {
        var world = await NominatedWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var admin = world.TenantAdmin.AccessToken;
        var portfolio = await PortfolioAsync(admin, "Growth 80/20");
        var account = await AccountAsync(world, world.OtherCustomer);
        await AssignAsync(admin, account, portfolio, adviceNote: Note).ShouldBeAsync(HttpStatusCode.OK);
        var path = $"{PathOf(account)}/assignments";

        (await HistoryAsync(admin, account)).Length.ShouldBe(1);
        await Send(HttpMethod.Get, path, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, path, world.OtherCustomerToken.AccessToken).ShouldBeAsync(HttpStatusCode.Forbidden);
        await Send(HttpMethod.Get, path, world.AdviserToken.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
        await Send(HttpMethod.Get, path, other.TenantAdmin.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
        await Send(HttpMethod.Get, $"{PathOf(Guid.NewGuid())}/assignments", admin).ShouldBeAsync(HttpStatusCode.NotFound);

        // A SystemAdmin reads portfolios and no advice.
        var system = (await Accounts.AccountHttp.SignInSystemAdmin()).AccessToken;
        var row = (await HistoryAsync(system, account)).ShouldHaveSingleItem();
        Names(row).ShouldNotContain("advice");
        Names(row).ShouldNotContain("adviceLines");
    }

    private static async Task<JsonElement[]> HistoryAsync(string accessToken, Guid accountId) =>
        (await ReadAsync(await Send(HttpMethod.Get, $"{PathOf(accountId)}/assignments", accessToken))).EnumerateArray().ToArray();
}
