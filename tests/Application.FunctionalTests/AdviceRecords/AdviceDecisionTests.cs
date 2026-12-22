using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>Advice-records R1, R19, R32, R33: what the Customer decided about given advice.</summary>
[Parallelizable]
public class AdviceDecisionTests : TestBase
{
    [Test]
    public async Task ADecision_IsAdded_AndTheLastOneIsTheDecision()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await PortfolioAsync(token, "Growth 80/20");
        var record = await OpenAsync(token, customer, Body(Recommendation("Assign", null, portfolio)));
        var given = await GiveAsync(token, customer, record);
        given.GetProperty("decision").ValueKind.ShouldBe(JsonValueKind.Null);
        var before = await CountsAsync();

        await ActAsync(token, customer, record, "decisions", DecisionBody("AcceptedInPart", " The first only. "))
            .ShouldBeAsync(HttpStatusCode.NoContent);
        var first = await GetAsync(token, customer, record);

        Names(first.GetProperty("decision")).ShouldBe(
            ["outcome", "decidedOn", "channel", "understanding", "note", "recordedBy", "recordedAt"]);
        TextOf(first.GetProperty("decision"), "outcome").ShouldBe("AcceptedInPart");
        TextOf(first.GetProperty("decision"), "decidedOn").ShouldBe("2026-12-22");
        TextOf(first.GetProperty("decision"), "channel").ShouldBe("Phone");
        TextOf(first.GetProperty("decision"), "understanding").ShouldBe("The customer described the fall of a third in their own words.");
        TextOf(first.GetProperty("decision"), "note").ShouldBe("The first only.");
        first.GetProperty("decision").GetProperty("recordedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        TextOf(first.GetProperty("decision").GetProperty("recordedBy"), "name").ShouldBe(world.Adviser.Name);
        RowVersionOf(first).ShouldNotBe(RowVersionOf(given));

        await ActAsync(world.TenantAdmin.AccessToken, customer, record, "decisions", DecisionBody()).ShouldBeAsync(HttpStatusCode.NoContent);
        var second = await GetAsync(token, customer, record);

        TextOf(second.GetProperty("decision"), "outcome").ShouldBe("Accepted");
        second.GetProperty("decisions").EnumerateArray().Select(line => TextOf(line, "outcome")).ShouldBe(["Accepted", "AcceptedInPart"]);
        second.GetProperty("decisions")[1].GetRawText().ShouldBe(first.GetProperty("decision").GetRawText());
        foreach (var field in Names(given).Except(["decision", "decisions", "rowVersion"]))
        {
            second.GetProperty(field).GetRawText().ShouldBe(given.GetProperty(field).GetRawText(), field);
        }

        (await CountsAsync()).ShouldBe(before, "a decision assigns nothing, opens nothing and proposes nothing");

        static Task<(int, int, int, int)> CountsAsync() => InDatabaseAsync(async db => (
            await db.Accounts.IgnoreQueryFilters().CountAsync(),
            await db.AccountPortfolioAssignments.IgnoreQueryFilters().CountAsync(),
            await db.Rebalances.IgnoreQueryFilters().CountAsync(),
            await db.OutboxMessages.IgnoreQueryFilters().CountAsync()));
    }

    [Test]
    public async Task EachRefusalOfADecision_Is400AtItsKey_AndAddsNoLine()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var record = await OpenAsync(token, customer, Body());
        await ShouldBeRefusedAsync(
            await ActAsync(token, customer, record, "decisions", DecisionBody()),
            "Status", "The advice record is in preparation and cannot be decided on.");
        await GiveAsync(token, customer, record);
        const string decidedOn = "DecidedOn is required and must be a date from the day the advice was given to the day after the current UTC day.";
        var refused = new (string Key, string Message, JsonObject Body)[]
        {
            ("Outcome", "Outcome is required and must be Accepted, Declined or AcceptedInPart.", DecisionBody("Maybe")),
            ("DecidedOn", decidedOn, DecisionBody(decidedOn: "2026-12-21")),
            ("DecidedOn", decidedOn, DecisionBody(decidedOn: null)),
            ("Channel", "Channel is required and must be InPerson, Phone, VideoCall, Email, Post or Other.", With("channel", null)),
            ("Understanding", "Understanding is required and must be at most 2000 characters.", With("understanding", " ")),
            ("Note", "Note is required for AcceptedInPart and must be at most 2000 characters.", DecisionBody("AcceptedInPart")),
            ("Note", "Note is required for AcceptedInPart and must be at most 2000 characters.", DecisionBody(note: new string('x', 2001)))
        };

        foreach (var (key, message, body) in refused)
        {
            await ShouldBeRefusedAsync(await ActAsync(token, customer, record, "decisions", body), key, message);
        }

        await ShouldBeRefusedAsync(
            await Send(HttpMethod.Post, $"{Path(customer, record)}/decisions", token, DecisionBody()), "RowVersion", "RowVersion is required.");
        await ActAsync(token, customer, record, "decisions", With("rowVersion", StaleRowVersion)).ShouldBeAsync(HttpStatusCode.Conflict);
        await ActAsync(token, customer, record, "decisions", With("recordedBy", "x")).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await GetAsync(token, customer, record)).GetProperty("decisions").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task ADecision_HasTheAccessOfAWrite()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.OtherCustomer.PublicId;
        var record = await OpenAsync(admin, customer, Body());
        var body = DecisionBody();
        body["rowVersion"] = RowVersionOf(await GiveAsync(admin, customer, record));
        var path = $"{Path(customer, record)}/decisions";

        await Send(HttpMethod.Post, path, null, body).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { (await AccountHttp.SignInSystemAdmin()).AccessToken, world.OtherCustomerToken.AccessToken, officer })
        {
            await Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { south.TenantAdmin.AccessToken, world.AdviserToken.AccessToken })
        {
            await Send(HttpMethod.Post, path, token, body).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await GetAsync(admin, customer, record)).GetProperty("decisions").GetArrayLength().ShouldBe(0);
    }

    private static JsonObject With(string field, JsonNode? value)
    {
        var body = DecisionBody();
        body[field] = value;
        return body;
    }
}
