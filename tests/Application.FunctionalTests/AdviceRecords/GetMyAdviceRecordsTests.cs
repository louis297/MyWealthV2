using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.GoalProjections;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.AdviceRecords;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R1, R40: the advice a Customer was given, read by the Customer.</summary>
[Parallelizable]
public class GetMyAdviceRecordsTests : TestBase
{
    private const string Mine = "/users/me/advice-records";

    [Test]
    public async Task ACustomer_ReadsWhatTheyWereGiven_WithoutTheFirmsPart()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var goal = FactFindHttp.GoalsOf(await FactFindHttp.SaveAsync(token, customer, FactFindHttp.FullBody()))[0].Id;
        await RiskProfileHttp.RecordAsync(token, customer, RiskProfileHttp.AssessmentBody(RiskProfileHttp.Riley));
        var (account, portfolio) = (await AccountAsync(world), await PortfolioAsync(token, "Growth 80/20"));
        await StatePurposeAsync(token, portfolio, "Growth");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", account, portfolio))
            .With("projections", new JsonArray(GoalProjectionHttp.Projection(goal, account))));
        await GiveAsync(token, customer, record);
        await ActAsync(token, customer, record, "decisions", DecisionBody(note: "Start in January.")).ShouldBeAsync(HttpStatusCode.NoContent);
        var staff = await GetAsync(token, customer, record);

        var mine = await ReadAsync(await Send(HttpMethod.Get, $"{Mine}/{record}", world.CustomerToken.AccessToken));

        Names(mine).ShouldBe(
        [
            "id", "status", "title", "scope", "replaces", "replacedBy", "changeFromEarlier", "factFind", "riskProfile", "netWorth",
            "recommendations", "projections", "otherAdvice", "given", "decision", "decisions", "document", "updatedAt"
        ]);
        foreach (var field in Names(mine).Except(["riskProfile", "recommendations", "projections", "given", "decision", "decisions"]))
        {
            mine.GetProperty(field).GetRawText().ShouldBe(staff.GetProperty(field).GetRawText(), field);
        }

        ShouldBeWithout(mine.GetProperty("riskProfile"), staff.GetProperty("riskProfile"), "withdrawn");
        var (row, staffRow) = (RecommendationsOf(mine).Single(), RecommendationsOf(staff).Single());
        Names(row).ShouldBe(Names(staffRow).Except(["missing"]));
        foreach (var field in Names(row).Except(["portfolio"]))
        {
            row.GetProperty(field).GetRawText().ShouldBe(staffRow.GetProperty(field).GetRawText(), field);
        }

        ShouldBeWithout(row.GetProperty("portfolio"), staffRow.GetProperty("portfolio"), "purposeStatedBy");
        mine.GetProperty("projections").GetArrayLength().ShouldBe(1);
        ShouldBeWithout(mine.GetProperty("projections")[0], staff.GetProperty("projections")[0], "missing");
        mine.GetProperty("projections")[0].GetProperty("result").GetProperty("projected").GetDecimal().ShouldBeGreaterThan(0m);
        ShouldBeWithout(mine.GetProperty("decision"), staff.GetProperty("decision"), "understanding", "recordedBy");
        ShouldBeWithout(mine.GetProperty("decisions")[0], staff.GetProperty("decisions")[0], "understanding", "recordedBy");
        var given = mine.GetProperty("given");
        Names(given).ShouldBe(["on", "channel", "at", "by", "adviser"]);
        (TextOf(given, "by"), TextOf(given, "adviser")).ShouldBe((world.Adviser.Name, world.Adviser.Name));
        mine.GetRawText().ShouldNotContain(world.Adviser.PublicId.ToString());

        var line = (await LinesAsync(world.CustomerToken.AccessToken, Mine)).ShouldHaveSingleItem();
        var staffLine = (await LinesAsync(token, Path(customer))).Single();
        Names(staffLine).ShouldContain("disclosure");
        ShouldBeWithout(line, staffLine, "disclosure");
    }

    [Test]
    public async Task ARecordInPreparation_AWithdrawnOne_AndAnothersRecord_AreNotTheirs()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var mine = world.CustomerToken.AccessToken;
        var draft = await OpenAsync(admin, customer, Body());
        var withdrawn = await OpenAsync(admin, customer, Body());
        await GiveAsync(admin, customer, withdrawn);
        await WithdrawAsync(admin, customer, withdrawn);
        var others = await OpenAsync(admin, world.OtherCustomer.PublicId, Body());
        await GiveAsync(admin, world.OtherCustomer.PublicId, others);

        var list = await ReadAsync(await Send(HttpMethod.Get, Mine, mine));

        list.GetProperty("items").GetArrayLength().ShouldBe(0);
        list.GetProperty("totalCount").GetInt32().ShouldBe(0);
        foreach (var id in new[] { draft, withdrawn, others, Guid.NewGuid() })
        {
            await Send(HttpMethod.Get, $"{Mine}/{id}", mine).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await LinesAsync(world.OtherCustomerToken.AccessToken, Mine)).Single().GetProperty("id").GetGuid().ShouldBe(others);
    }

    [Test]
    public async Task ALaterRecord_NamesTheEarlierOne_WhileThatIsNotWithdrawn()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var first = await OpenAsync(token, customer, Body());
        await GiveAsync(token, customer, first);
        var body = Body();
        body["replaces"] = first;
        body["changeFromEarlier"] = "Less in shares.";
        var second = await OpenAsync(token, customer, body);
        await GiveAsync(token, customer, second);

        (await MineAsync(second)).GetProperty("replaces").GetProperty("id").GetGuid().ShouldBe(first);
        (await MineAsync(first)).GetProperty("replacedBy").GetProperty("id").GetGuid().ShouldBe(second);
        (await LinesAsync(world.CustomerToken.AccessToken, Mine)).Select(line => line.GetProperty("replaced").GetBoolean())
            .ShouldBe([false, true]);

        // R35 refuses this withdrawal since 2026-12-24; a pair from before that day can have it.
        await InDatabaseAsync(async db =>
        {
            var earlier = await db.AdviceRecords.IgnoreQueryFilters().SingleAsync(row => row.PublicId == first);
            earlier.Withdraw(new AdvicePerson(world.Adviser.Id, world.Adviser.Name), DateTimeOffset.UtcNow, "Recorded twice.");
            await db.SaveChangesAsync();
        });

        var later = await MineAsync(second);
        later.GetProperty("replaces").ValueKind.ShouldBe(JsonValueKind.Null);
        TextOf(later, "changeFromEarlier").ShouldBe("Less in shares.");
        (await GetAsync(token, customer, second)).GetProperty("replaces").GetProperty("id").GetGuid().ShouldBe(first);

        async Task<JsonElement> MineAsync(Guid record) =>
            await ReadAsync(await Send(HttpMethod.Get, $"{Mine}/{record}", world.CustomerToken.AccessToken));
    }

    [Test]
    public async Task ACallerWhoIsNotACustomer_Gets404()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var admin = world.TenantAdmin.AccessToken;
        var record = await OpenAsync(admin, world.Customer.PublicId, Body());
        await GiveAsync(admin, world.Customer.PublicId, record);

        foreach (var path in new[] { Mine, $"{Mine}/{record}" })
        {
            await Send(HttpMethod.Get, path, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
            await Send(HttpMethod.Get, path, world.CustomerToken.AccessToken).ShouldBeAsync(HttpStatusCode.OK);
            foreach (var token in new[]
                     {
                         admin, world.AdviserToken.AccessToken, officer, (await AccountHttp.SignInSystemAdmin()).AccessToken
                     })
            {
                await Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.NotFound);
            }
        }
    }

    private static Task WithdrawAsync(string token, Guid customer, Guid record) =>
        ActAsync(token, customer, record, "withdraw", new JsonObject { ["note"] = "A mistake." }).ShouldBeAsync(HttpStatusCode.NoContent);

    /// <summary><paramref name="mine"/> is <paramref name="staff"/> without <paramref name="left"/>.</summary>
    private static void ShouldBeWithout(JsonElement mine, JsonElement staff, params string[] left)
    {
        Names(mine).ShouldBe(Names(staff).Except(left));
        foreach (var field in Names(mine))
        {
            mine.GetProperty(field).GetRawText().ShouldBe(staff.GetProperty(field).GetRawText(), field);
        }
    }
}
