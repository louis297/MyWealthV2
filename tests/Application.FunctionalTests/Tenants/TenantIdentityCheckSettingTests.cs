using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Due-diligence-identity-checks R6, R7, R35; tenants R28: <c>identityChecks</c> on the tenant routes and
/// <c>GET /identity-check-connections</c>.</summary>
[Parallelizable]
public class TenantIdentityCheckSettingTests : TestBase
{
    private const string ConnectionsPath = "/identity-check-connections";

    private const string ShapeMessage = "IdentityChecks must give a connection or null.";

    private const string UnknownMessage = "Unknown identity check connection.";

    private static object CreateBody(string code, object? identityChecks) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        identityChecks
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? identityChecks)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, identityChecks));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, string code, object? identityChecks)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = "Firm " + code,
            identityChecks,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    /// <summary>The three members of <c>identityChecks</c> on a tenant item; a member that is missing reads
    /// "missing".</summary>
    private static (string? Connection, string? Country, string? CountryName) IdentityChecks(JsonElement item)
    {
        if (!item.TryGetProperty("identityChecks", out var setting) || setting.ValueKind != JsonValueKind.Object)
        {
            return ("missing", "missing", "missing");
        }

        setting.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["connection", "country", "countryName"], ignoreOrder: true);
        return (Text(setting, "connection"), Text(setting, "country"), Text(setting, "countryName"));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static async Task<string[]> IdentityChecksErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("IdentityChecks", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    [Test]
    public async Task Create_WithoutTheField_GivesNoConnection_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "idcheck-default", null);

        (string?, string?, string?) expected = (null, null, null);
        IdentityChecks(await GetAsync(system, $"/tenants/{id}")).ShouldBe(expected);
        IdentityChecks(await GetAsync(system, "/tenants/by-code/idcheck-default")).ShouldBe(expected);
        IdentityChecks((await GetAsync(system, "/tenants?search=idcheck-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(expected);
    }

    [Test]
    public async Task Create_WithAConnection_KeepsIt_AndShowsItsCountry()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "idcheck-own", new { connection = "simulator" });

        IdentityChecks(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", "NZ", "New Zealand"));
    }

    [Test]
    public async Task Update_WithAConnection_SetsIt_AndWithNull_ClearsIt()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "idcheck-update", null);

        var set = await UpdateAsync(system, id, "idcheck-update", new { connection = "simulator" });
        set.StatusCode.ShouldBe(HttpStatusCode.NoContent, await set.Content.ReadAsStringAsync());
        IdentityChecks(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", "NZ", "New Zealand"));

        var cleared = await UpdateAsync(system, id, "idcheck-update", new { connection = (string?)null });
        cleared.StatusCode.ShouldBe(HttpStatusCode.NoContent, await cleared.Content.ReadAsStringAsync());
        IdentityChecks(await GetAsync(system, $"/tenants/{id}")).ShouldBe((null, null, null));
    }

    [Test]
    public async Task Update_WithoutTheField_LeavesTheSetting()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "idcheck-keep", new { connection = "simulator" });

        var response = await UpdateAsync(system, id, "idcheck-keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        IdentityChecks(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", "NZ", "New Zealand"));
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no connection", new { });
        yield return new TestCaseData("connection a number", new { connection = 5 });
        yield return new TestCaseData("connection true", new { connection = true });
        yield return new TestCaseData("another member", new { connection = "simulator", other = 1 });
        yield return new TestCaseData("a text", "simulator");
        yield return new TestCaseData("a list", new[] { "simulator" });
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtIdentityChecks_OnCreateAndOnUpdate(string description, object identityChecks)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "idcheck-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, identityChecks));
        (await IdentityChecksErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, new { connection = "simulator" });
        var update = await UpdateAsync(system, id, code, identityChecks);
        (await IdentityChecksErrorsAsync(update)).ShouldBe([ShapeMessage], description);
        IdentityChecks(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", "NZ", "New Zealand"));
    }

    [TestCase("other")]
    [TestCase("Not A Name")]
    public async Task AConnectionNotConfigured_IsRefusedAtIdentityChecks_OnCreateAndOnUpdate(string connection)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "idcheck-unknown-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, new { connection }));
        (await IdentityChecksErrorsAsync(create)).ShouldBe([UnknownMessage]);

        var id = await CreateAsync(system, code, null);
        (await IdentityChecksErrorsAsync(await UpdateAsync(system, id, code, new { connection }))).ShouldBe([UnknownMessage]);
    }

    [Test]
    public async Task AConnectionNoLongerConfigured_KeepsItsName_AndShowsNoCountry()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "idcheck-gone", new { connection = "simulator" });
        FunctionalTestSetup.WebApiServices.GetRequiredService<FakeIdentityCheckConnections>().Unconfigured = true;

        IdentityChecks(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", null, null));
    }

    [Test]
    public async Task ATenantAdmin_ReadsTheSettingOnTheFirmsOwnItem()
    {
        var (tenant, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Idcheck Firm", "idcheck-firm", "tess@idcheck.example",
            adviserEmail: "ann@idcheck.example", customerEmail: "ned@idcheck.example");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await db.Tenants.SingleAsync(row => row.Id == tenant.Id);
            stored.SetIdentityCheckConnection("simulator");
            await db.SaveChangesAsync();
        }

        IdentityChecks(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/idcheck-firm"))
            .ShouldBe(("simulator", "NZ", "New Zealand"));
    }

    [Test]
    public async Task Connections_WithoutBearer_Return401WithoutRedirect()
    {
        var response = await TenantHttp.Send(HttpMethod.Get, ConnectionsPath, accessToken: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task Connections_SystemAdmin_GetsNameAdapterAndCountry_OnPageOne_AndNoChecksUntilTheFirstSend()
    {
        var system = await TenantHttp.SignInSystemAdmin();

        var response = await TenantHttp.Send(HttpMethod.Get, ConnectionsPath, system.AccessToken);

        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        var root = json.RootElement;
        root.GetProperty("page").GetInt32().ShouldBe(1);
        root.GetProperty("totalCount").GetInt32().ShouldBe(1);
        var item = root.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("name").GetString().ShouldBe("simulator");
        item.GetProperty("adapter").GetString().ShouldBe("Simulator");
        item.GetProperty("country").GetString().ShouldBe("NZ");
        item.GetProperty("countryName").GetString().ShouldBe("New Zealand");
        item.GetProperty("checks").ValueKind.ShouldBe(JsonValueKind.Null);
        item.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["name", "adapter", "country", "countryName", "checks"], ignoreOrder: true);
    }

    [Test]
    public async Task Connections_SystemAdmin_SeesTheLastSend_WithTheFailureAsAName()
    {
        var succeeded = new DateTimeOffset(2026, 12, 16, 3, 0, 41, TimeSpan.Zero);
        var state = IdentityCheckConnectionState.Start("simulator");
        state.Succeeded(succeeded);
        state.Failed(IdentityCheckFailure.Unavailable, succeeded.AddMinutes(1));
        var other = IdentityCheckConnectionState.Start("not-configured");
        other.Succeeded(succeeded);
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.IdentityCheckConnectionStates.AddRange(state, other);
            await db.SaveChangesAsync();
        }

        var system = await TenantHttp.SignInSystemAdmin();

        var response = await TenantHttp.Send(HttpMethod.Get, ConnectionsPath, system.AccessToken);

        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
        var checks = json.RootElement.GetProperty("items").EnumerateArray().Single().GetProperty("checks");
        checks.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["lastSucceededAt", "lastFailedAt", "lastFailure"], ignoreOrder: true);
        checks.GetProperty("lastSucceededAt").GetDateTimeOffset().ShouldBe(succeeded);
        checks.GetProperty("lastFailedAt").GetDateTimeOffset().ShouldBe(succeeded.AddMinutes(1));
        checks.GetProperty("lastFailure").GetString().ShouldBe("Unavailable");
    }

    [Test]
    public async Task Connections_TenantAdminAdviserAndCustomer_Return403()
    {
        var (_, _, customer, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Idcheck Firm", "idcheck-firm", "tess@idcheck.example",
            adviserEmail: "ann@idcheck.example", customerEmail: "ned@idcheck.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@idcheck.example", "Password1!", "idcheck-firm");
        var customerToken = await TestApp.IssueAccessTokenAsync(customer);

        foreach (var token in new[] { tenantAdmin.AccessToken, adviser.AccessToken, customerToken.AccessToken })
        {
            (await TenantHttp.Send(HttpMethod.Get, ConnectionsPath, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }
}
