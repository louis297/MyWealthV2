using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Disclosure.DisclosureHttp;

namespace MyWealthV2.Application.FunctionalTests.Disclosure;

/// <summary>Advice-disclosure R1, R13 to R16: a TenantAdmin writes what the firm states about an Adviser, each write a new
/// version, and the Adviser reads their own.</summary>
[Parallelizable]
public class AdviserStatementTests : TestBase
{
    private const string Mine = "/users/me/adviser-statement";

    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await Send(HttpMethod.Get, AdviserPath(Guid.NewGuid()), null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, AdviserPath(Guid.NewGuid(), 1), "not-a-token").ShouldBeAsync(HttpStatusCode.Unauthorized);
        await PutAdviserAsync(null, Guid.NewGuid(), AdviserBody(0)).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, Mine, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AnAdviserWithNothingWritten_ReadsVersion0()
    {
        var world = await NominatedWorld.CreateAsync();
        var adviser = world.Adviser;

        (await GetAsync(world.TenantAdmin.AccessToken, AdviserPath(adviser.PublicId))).GetRawText().ShouldBe(
            $$"""{"adviser":{"id":"{{adviser.PublicId}}","name":"{{adviser.Name}}"},"version":0,"financialAdviser":null,"reliability":null,"changedIn":null,"writtenBy":null,"writtenAt":null,"versions":[]}""");
        (await GetAsync(world.AdviserToken.AccessToken, Mine)).GetRawText().ShouldBe(
            $$"""{"adviser":{"id":"{{adviser.PublicId}}","name":"{{adviser.Name}}"},"version":0,"financialAdviser":null,"reliability":null,"changedIn":null,"writtenAt":null,"versions":[]}""");
    }

    [Test]
    public async Task ThreeVersions_SayWhichOneChangedTheStatement_AndTheAdviserReadsThem_WithoutTheWriter()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = world.Adviser.PublicId;
        await WriteAdviserAsync(admin, id, 0, material: false);
        await WriteAdviserAsync(admin, id, 1, reliability: " Censured on 1 March 2026. ", material: true);
        await WriteAdviserAsync(world.SecondTenantAdmin.AccessToken, id, 2, financialAdviser: false, material: false);

        var item = await GetAsync(admin, AdviserPath(id));

        item.GetProperty("version").GetInt32().ShouldBe(3);
        item.GetProperty("financialAdviser").GetBoolean().ShouldBeFalse();
        item.GetProperty("reliability").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("changedIn").GetInt32().ShouldBe(2);
        item.GetProperty("writtenBy").GetProperty("name").GetString().ShouldBe("Tia Admin");
        item.GetProperty("writtenAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        Names(item.GetProperty("versions")[0]).ShouldBe(["version", "writtenAt", "material"]);
        Column(item.GetProperty("versions"), "version").ShouldBe(["3", "2", "1"]);
        Column(item.GetProperty("versions"), "material").ShouldBe(["False", "True", "True"]);

        var second = await GetAsync(admin, AdviserPath(id, 2));
        Names(second).ShouldBe(
            ["adviser", "version", "financialAdviser", "reliability", "changedIn", "writtenBy", "writtenAt"]);
        second.GetProperty("reliability").GetString().ShouldBe("Censured on 1 March 2026.");
        foreach (var number in new[] { 0, 4 })
        {
            await Send(HttpMethod.Get, AdviserPath(id, number), admin).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        var mine = await GetAsync(world.AdviserToken.AccessToken, Mine);
        Names(mine).ShouldBe(["adviser", "version", "financialAdviser", "reliability", "changedIn", "writtenAt", "versions"]);
        mine.GetProperty("versions").GetRawText().ShouldBe(item.GetProperty("versions").GetRawText());
    }

    [Test]
    public async Task ARenamedWriter_IsReadWithTheNameOfThen()
    {
        var world = await NominatedWorld.CreateAsync();
        await WriteAdviserAsync(world.SecondTenantAdmin.AccessToken, world.Adviser.PublicId, 0);
        var writer = (await GetAsync(world.TenantAdmin.AccessToken, AdviserPath(world.Adviser.PublicId))).GetProperty("writtenBy");
        await RenameAsync(writer.GetProperty("id").GetGuid(), "Tia Changed");

        (await GetAsync(world.TenantAdmin.AccessToken, AdviserPath(world.Adviser.PublicId))).GetProperty("writtenBy").GetRawText()
            .ShouldBe(writer.GetRawText());
        writer.GetProperty("name").GetString().ShouldBe("Tia Admin");
    }

    [Test]
    public async Task AStaleReplaces_Returns409_AndTwoFirstWritesAtOnceStoreOne()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => PutAdviserAsync(admin, world.Adviser.PublicId, AdviserBody(0))));

        responses.Select(response => (int)response.StatusCode).Order().ShouldBe([204, 409]);
        await PutAdviserAsync(admin, world.Adviser.PublicId, AdviserBody(0)).ShouldBeStaleAsync();
        await PutAdviserAsync(admin, world.Adviser.PublicId, AdviserBody(2)).ShouldBeStaleAsync();
        (await StoredAsync<AdviserStatementVersion>(world.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task AWrongShape_Returns400_AtItsKey_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var cases = new (string Key, Action<JsonObject> Change)[]
        {
            ("Replaces", body => body.Remove("replaces")),
            ("FinancialAdviser", body => body.Remove("financialAdviser")),
            ("Reliability", body => body["reliability"] = new string('a', 2001)),
            ("Material", body => body["material"] = null)
        };

        foreach (var (key, change) in cases)
        {
            var body = AdviserBody(0);
            change(body);
            (await CustodialHttp.ErrorsAsync(await PutAdviserAsync(admin, world.Adviser.PublicId, body))).Keys.ShouldBe([key]);
        }

        foreach (var field in new[] { "version", "changedIn", "writtenBy", "adviserId" })
        {
            var body = AdviserBody(0);
            body[field] = null;
            await PutAdviserAsync(admin, world.Adviser.PublicId, body).ShouldBeAsync(HttpStatusCode.BadRequest);
        }

        (await StoredAsync<AdviserStatementVersion>(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task OnlyATenantAdmin_ReadsAndWritesIt_AndOnlyAnAdviserReadsTheirOwn()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await WriteAdviserAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId, 0);
        var path = AdviserPath(world.Adviser.PublicId);

        foreach (var token in new[] { world.AdviserToken.AccessToken, officer, world.CustomerToken.AccessToken, system })
        {
            await Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.Forbidden);
            await Send(HttpMethod.Get, AdviserPath(world.Adviser.PublicId, 1), token).ShouldBeAsync(HttpStatusCode.Forbidden);
            await PutAdviserAsync(token, world.Adviser.PublicId, AdviserBody(1)).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { world.TenantAdmin.AccessToken, officer, world.CustomerToken.AccessToken, system })
        {
            await Send(HttpMethod.Get, Mine, token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await GetAsync(world.AdviserToken.AccessToken, Mine)).GetProperty("version").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task AnIdThatIsNotAnAdviserOfTheTenant_Returns404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var admin = north.TenantAdmin.AccessToken;
        await WriteAdviserAsync(south.TenantAdmin.AccessToken, south.Adviser.PublicId, 0);

        foreach (var id in new[] { south.Adviser.PublicId, north.Customer.PublicId, Guid.NewGuid() })
        {
            await Send(HttpMethod.Get, AdviserPath(id), admin).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Get, AdviserPath(id, 1), admin).ShouldBeAsync(HttpStatusCode.NotFound);
            await PutAdviserAsync(admin, id, AdviserBody(0)).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await StoredAsync<AdviserStatementVersion>(north.Tenant.Id)).ShouldBe(0);
        (await StoredAsync<AdviserStatementVersion>(south.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task ADisabledAdviser_HasOneAsAnyOther()
    {
        var world = await NominatedWorld.CreateAsync();
        var gone = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Gina Gone", "gina@north-advisory.example", "Password1!", world.Tenant.Id);
        await DisableAsync(gone.PublicId);

        await WriteAdviserAsync(world.TenantAdmin.AccessToken, gone.PublicId, 0, financialAdviser: false);

        (await GetAsync(world.TenantAdmin.AccessToken, AdviserPath(gone.PublicId))).GetProperty("version").GetInt32().ShouldBe(1);
    }
}
