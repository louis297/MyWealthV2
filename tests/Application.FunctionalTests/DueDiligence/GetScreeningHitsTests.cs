using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R1, R44: <c>GET /screening-hits</c>, the hits of the firm.</summary>
[Parallelizable]
public class GetScreeningHitsTests : TestBase
{
    private const string Path = "/screening-hits";

    private static async Task<JsonElement> ListAsync(string accessToken, string query = "") =>
        await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, Path + query, accessToken));

    private static string[] Names(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray();

    [Test]
    public async Task TheHitsOfTheFirm_AreListedOldestFirst_WithTheirCustomerAndParty_AndNoActions()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(token, customer, party, [ScreeningHttp.Entry(name: "First Entry")]);
        await ScreeningHttp.OwnSearchAsync(token, customer, party, [ScreeningHttp.Entry("Sanctions", name: "Second Entry")]);

        var list = await ListAsync(token);

        list.GetProperty("totalCount").GetInt32().ShouldBe(2);
        Names(list).ShouldBe(["First Entry", "Second Entry"]);
        var item = list.GetProperty("items")[0];
        item.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(customer);
        item.GetProperty("customer").GetProperty("name").GetString().ShouldBe(world.Customer.Name);
        item.GetProperty("party").GetGuid().ShouldBe(party);
        item.GetProperty("status").GetString().ShouldBe("Open");
        item.TryGetProperty("actions", out _).ShouldBeFalse();
    }

    [Test]
    public async Task TheFilters_TakeOneOrMoreNames()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(token, customer, party,
        [
            ScreeningHttp.Entry(name: "Open Exposed"),
            ScreeningHttp.Entry("Sanctions", name: "Matched Listed"),
            ScreeningHttp.Entry(name: "Proposed Exposed")
        ]);
        var hits = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer));
        var matched = hits.Single(hit => hit.GetProperty("name").GetString() == "Matched Listed");
        var proposed = hits.Single(hit => hit.GetProperty("name").GetString() == "Proposed Exposed");
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
            ScreeningHttp.HitPath(customer, matched.GetProperty("id").GetGuid(), "match"), token,
            new Dictionary<string, object?> { ["note"] = "Our customer.", ["rowVersion"] = matched.GetProperty("rowVersion").GetString() }));
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
            ScreeningHttp.HitPath(customer, proposed.GetProperty("id").GetGuid(), "dismiss"), token,
            new Dictionary<string, object?> { ["note"] = "Not our customer.", ["rowVersion"] = proposed.GetProperty("rowVersion").GetString() }));

        Names(await ListAsync(token, "?status=Open,NotAMatchProposed")).ShouldBe(["Open Exposed", "Proposed Exposed"]);
        Names(await ListAsync(token, "?status=Match")).ShouldBe(["Matched Listed"]);
        Names(await ListAsync(token, "?kind=Sanctions")).ShouldBe(["Matched Listed"]);
        Names(await ListAsync(token, "?kind=PoliticallyExposedPerson,Sanctions&status=Open")).ShouldBe(["Open Exposed"]);
    }

    [Test]
    public async Task AnUnknownName_IsRefusedAtStatusOrKind()
    {
        var (world, _) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.TenantAdmin.AccessToken;

        (await EvidenceHttp.ErrorKeysAsync(await DueDiligenceHttp.Send(HttpMethod.Get, Path + "?status=Open,Closed", token)))
            .ShouldBe(["Status"]);
        (await EvidenceHttp.ErrorKeysAsync(await DueDiligenceHttp.Send(HttpMethod.Get, Path + "?kind=AdverseMedia", token)))
            .ShouldBe(["Kind"]);
        (await EvidenceHttp.ErrorKeysAsync(await DueDiligenceHttp.Send(HttpMethod.Get, Path + "?status=open", token)))
            .ShouldBe(["Status"]);
    }

    [Test]
    public async Task OnlyTheHitsOfTheCallersTenant_AreListed()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var (south, southParty) = await EvidenceHttp.RecordedWorldAsync("South Advisory", "south-advisory");
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party, [ScreeningHttp.Entry(name: "North Entry")]);
        await ScreeningHttp.OwnSearchAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, southParty, [ScreeningHttp.Entry(name: "South Entry")]);

        Names(await ListAsync(world.TenantAdmin.AccessToken)).ShouldBe(["North Entry"]);
        Names(await ListAsync(south.TenantAdmin.AccessToken)).ShouldBe(["South Entry"]);
    }

    [Test]
    public async Task AnAdviserASystemAdminAndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, _) = await EvidenceHttp.RecordedWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.AdviserToken.AccessToken, system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await DueDiligenceHttp.Send(HttpMethod.Get, Path, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await DueDiligenceHttp.Send(HttpMethod.Get, Path, accessToken: null);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
    }
}
