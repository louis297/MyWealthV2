using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R1, R25 to R30: the four actions on a hit and the four-eyes rule.</summary>
[Parallelizable]
public class ScreeningHitDecisionTests : TestBase
{
    private const string Note = "Born 1961, our customer 1990. The passport we saw agrees with 1990.";

    /// <summary>The world of the evidence tests with an own search by Tess that found one entry: the hit.</summary>
    private static async Task<(NominatedWorld World, Guid Hit)> HitWorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync(name, code);
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party, [ScreeningHttp.Entry()]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .Single().GetProperty("id").GetGuid();
        return (world, hit);
    }

    private static async Task<JsonElement> HitAsync(string accessToken, Guid customerId, Guid hitId) =>
        ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(accessToken, customerId))
            .Single(hit => hit.GetProperty("id").GetGuid() == hitId);

    /// <summary>Posts the action with the hit's current row version unless the body has one.</summary>
    private static async Task<HttpResponseMessage> ActAsync(
        string accessToken, Guid customerId, Guid hitId, string action, Dictionary<string, object?>? body = null)
    {
        body ??= new Dictionary<string, object?> { ["note"] = Note };
        if (!body.ContainsKey("rowVersion"))
        {
            body["rowVersion"] = (await HitAsync(accessToken, customerId, hitId)).GetProperty("rowVersion").GetString();
        }

        return await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customerId, hitId, action), accessToken, body);
    }

    private static async Task<string> StatusAsync(string accessToken, Guid customerId, Guid hitId) =>
        (await HitAsync(accessToken, customerId, hitId)).GetProperty("status").GetString()!;

    [Test]
    public async Task AMatch_TakesOnePerson_AndIsKeptWithItsNote()
    {
        var (world, hit) = await HitWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;

        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, customer, hit, "match", new() { ["note"] = "  The entry is our customer.  " }));

        var item = await HitAsync(token, customer, hit);
        item.GetProperty("status").GetString().ShouldBe("Match");
        var action = item.GetProperty("actions").EnumerateArray().Single();
        action.GetProperty("action").GetString().ShouldBe("Matched");
        action.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        action.GetProperty("note").GetString().ShouldBe("The entry is our customer.");
        (await ScreeningHttp.GetScreeningAsync(token, customer)).GetProperty("screened").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task NotAMatch_TakesTwoPeople_AndThePersonWhoProposedCannotConfirm()
    {
        var (world, hit) = await HitWorldAsync();
        var tess = world.TenantAdmin.AccessToken;
        var tia = world.SecondTenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;

        await DecisionHttp.ShouldBeNoContent(await ActAsync(tess, customer, hit, "dismiss"));
        (await StatusAsync(tess, customer, hit)).ShouldBe("NotAMatchProposed");
        (await ScreeningHttp.GetScreeningAsync(tess, customer)).GetProperty("screened").GetBoolean().ShouldBeFalse();

        var own = await ActAsync(tess, customer, hit, "confirm", new() { ["note"] = null });
        (await DecisionHttp.ErrorsAtAsync(own, "Status"))
            .ShouldBe(["A hit must be confirmed as not a match by someone other than the person who proposed it."]);

        await DecisionHttp.ShouldBeNoContent(await ActAsync(tia, customer, hit, "confirm", new()));
        var item = await HitAsync(tess, customer, hit);
        item.GetProperty("status").GetString().ShouldBe("NotAMatch");
        item.GetProperty("actions").EnumerateArray()
            .Select(action => (action.GetProperty("action").GetString(), action.GetProperty("by").GetProperty("name").GetString()))
            .ShouldBe([("Dismissed", "Tess Admin"), ("Confirmed", "Tia Admin")]);
        item.GetProperty("actions")[1].GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        (await ScreeningHttp.GetScreeningAsync(tess, customer)).GetProperty("screened").GetBoolean().ShouldBeTrue();
    }

    [TestCase("match")]
    [TestCase("dismiss")]
    [TestCase("confirmed")]
    public async Task AReopening_FromEachDecision_MakesTheHitOpenAgain(string from)
    {
        var (world, hit) = await HitWorldAsync();
        var tess = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        if (from == "match")
        {
            await DecisionHttp.ShouldBeNoContent(await ActAsync(tess, customer, hit, "match"));
        }
        else
        {
            await DecisionHttp.ShouldBeNoContent(await ActAsync(tess, customer, hit, "dismiss"));
            if (from == "confirmed")
            {
                await DecisionHttp.ShouldBeNoContent(await ActAsync(world.SecondTenantAdmin.AccessToken, customer, hit, "confirm", new()));
            }
        }

        await DecisionHttp.ShouldBeNoContent(await ActAsync(tess, customer, hit, "reopen", new() { ["note"] = "A new passport was seen." }));

        (await StatusAsync(tess, customer, hit)).ShouldBe("Open");
        (await ScreeningHttp.GetScreeningAsync(tess, customer)).GetProperty("screened").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AnActionFromAStatusItDoesNotLeave_IsRefusedAtStatus()
    {
        var (world, hit) = await HitWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;

        (await DecisionHttp.ErrorsAtAsync(await ActAsync(token, customer, hit, "reopen"), "Status"))
            .ShouldBe(["The hit is Open and cannot be reopened."]);
        (await DecisionHttp.ErrorsAtAsync(await ActAsync(token, customer, hit, "confirm", new()), "Status"))
            .ShouldBe(["The hit is Open and cannot be confirmed."]);
        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, customer, hit, "match"));
        (await DecisionHttp.ErrorsAtAsync(await ActAsync(token, customer, hit, "dismiss"), "Status"))
            .ShouldBe(["The hit is Match and cannot be dismissed."]);
        (await DecisionHttp.ErrorsAtAsync(await ActAsync(token, customer, hit, "match"), "Status"))
            .ShouldBe(["The hit is Match and cannot be matched."]);
    }

    [Test]
    public async Task AMissingNote_IsRefusedAtNote_AndAFieldOfNoRule_Is400()
    {
        var (world, hit) = await HitWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;

        foreach (var action in new[] { "match", "dismiss" })
        {
            (await DecisionHttp.ErrorsAtAsync(await ActAsync(token, customer, hit, action, new()), "Note"))
                .ShouldBe(["Note is required and must be at most 1000 characters."]);
        }

        var extra = await ActAsync(token, customer, hit, "match", new() { ["note"] = Note, ["kind"] = "Sanctions" });
        extra.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var noRowVersion = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.HitPath(customer, hit, "match"), token, new Dictionary<string, object?> { ["note"] = Note });
        (await EvidenceHttp.ErrorKeysAsync(noRowVersion)).ShouldBe(["RowVersion"]);
        (await StatusAsync(token, customer, hit)).ShouldBe("Open");
    }

    [Test]
    public async Task AStaleRowVersion_Returns409_AndChangesNothing()
    {
        var (world, hit) = await HitWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var stale = (await HitAsync(token, customer, hit)).GetProperty("rowVersion").GetString();
        await DecisionHttp.ShouldBeNoContent(await ActAsync(token, customer, hit, "dismiss"));

        var response = await ActAsync(token, customer, hit, "match", new() { ["note"] = Note, ["rowVersion"] = stale });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
        (await EvidenceHttp.CodeAsync(response)).ShouldBe("stale_row_version");
        (await StatusAsync(token, customer, hit)).ShouldBe("NotAMatchProposed");
    }

    [Test]
    public async Task AHitOfAnotherCustomer_OrOfAnotherTenant_Gets404_AndNothingChanges()
    {
        var (world, hit) = await HitWorldAsync();
        var (south, southHit) = await HitWorldAsync("South Advisory", "south-advisory");
        var rowVersion = (await HitAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, hit)).GetProperty("rowVersion").GetString();
        var body = new Dictionary<string, object?> { ["note"] = Note, ["rowVersion"] = rowVersion };

        var otherTenant = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.HitPath(world.Customer.PublicId, hit, "match"), south.TenantAdmin.AccessToken, body);
        var otherCustomer = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.HitPath(world.OtherCustomer.PublicId, hit, "match"), world.TenantAdmin.AccessToken, body);
        var hitOfAnotherTenant = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.HitPath(world.Customer.PublicId, southHit, "match"), world.TenantAdmin.AccessToken, body);
        var unknown = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.HitPath(world.Customer.PublicId, Guid.NewGuid(), "match"), world.TenantAdmin.AccessToken, body);

        foreach (var response in new[] { otherTenant, otherCustomer, hitOfAnotherTenant, unknown })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, await response.Content.ReadAsStringAsync());
        }

        (await StatusAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, hit)).ShouldBe("Open");
        (await StatusAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southHit)).ShouldBe("Open");
    }

    [Test]
    public async Task AnAdviserASystemAdminAndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, hit) = await HitWorldAsync();
        var customer = world.Customer.PublicId;
        var system = await AccountHttp.SignInSystemAdmin();
        var body = new Dictionary<string, object?> { ["note"] = Note, ["rowVersion"] = "AAAAAAAAAAE=" };

        foreach (var action in new[] { "match", "dismiss", "confirm", "reopen" })
        {
            foreach (var token in new[] { world.AdviserToken.AccessToken, system.AccessToken, world.CustomerToken.AccessToken })
            {
                (await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hit, action), token, body))
                    .StatusCode.ShouldBe(HttpStatusCode.Forbidden, action);
            }

            var anonymous = await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hit, action), null, body);
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            anonymous.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task AHitOfASubmittedRecord_IsDecided_AndTheRecordsRowVersionStays()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        var tess = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await ScreeningHttp.OwnSearchAsync(tess, customer, party, [ScreeningHttp.Entry()]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(tess, customer)).Single().GetProperty("id").GetGuid();
        var before = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(tess, customer));

        await DecisionHttp.ShouldBeNoContent(await ActAsync(tess, customer, hit, "dismiss"));
        await DecisionHttp.ShouldBeNoContent(await ActAsync(world.SecondTenantAdmin.AccessToken, customer, hit, "confirm", new()));

        DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(tess, customer)).ShouldBe(before);
        (await StatusAsync(tess, customer, hit)).ShouldBe("NotAMatch");
    }
}
