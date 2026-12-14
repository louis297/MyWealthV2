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

/// <summary>Due-diligence-screening R6, R7, R46; tenants R26: <c>screening</c> on the tenant routes and
/// <c>GET /screening-connections</c>.</summary>
[Parallelizable]
public class TenantScreeningSettingsTests : TestBase
{
    private const string ConnectionsPath = "/screening-connections";

    private const string ShapeMessage =
        "Screening must give a connection or null, approvalWaits as true or false, and repeatDays as null or a number from 1 to 366.";

    private const string UnknownMessage = "Unknown screening connection.";

    private static object CreateBody(string code, object? screening) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        screening
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? screening)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, screening));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, string code, object? screening)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = "Firm " + code,
            screening,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    /// <summary>The five members of <c>screening</c> on a tenant item, or the defaults when one is missing.</summary>
    private static (string? Connection, bool? ApprovalWaits, int? RepeatDays, string? Country, string? CountryName) Screening(
        JsonElement item)
    {
        if (!item.TryGetProperty("screening", out var screening) || screening.ValueKind != JsonValueKind.Object)
        {
            return default;
        }

        return (
            Text(screening, "connection"),
            screening.TryGetProperty("approvalWaits", out var waits) && waits.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? waits.GetBoolean()
                : null,
            screening.TryGetProperty("repeatDays", out var days) && days.ValueKind == JsonValueKind.Number ? days.GetInt32() : null,
            Text(screening, "country"),
            Text(screening, "countryName"));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static async Task<string[]> ScreeningErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("Screening", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    [Test]
    public async Task Create_WithoutTheField_GivesNoConnection_ApprovalWaits_And30Days_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "screen-default", null);

        (string?, bool?, int?, string?, string?) expected = (null, true, 30, null, null);
        Screening(await GetAsync(system, $"/tenants/{id}")).ShouldBe(expected);
        Screening(await GetAsync(system, "/tenants/by-code/screen-default")).ShouldBe(expected);
        Screening((await GetAsync(system, "/tenants?search=screen-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(expected);
    }

    [Test]
    public async Task Create_WithTheSettings_KeepsThem_AndShowsTheCountryOfTheConnection()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "screen-own", new { connection = "simulator", approvalWaits = false, repeatDays = 90 });

        Screening(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", false, 90, "NZ", "New Zealand"));
    }

    [Test]
    public async Task Create_WithNoRepeat_KeepsNull()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "screen-norepeat", new { connection = (string?)null, approvalWaits = true, repeatDays = (int?)null });

        var item = await GetAsync(system, $"/tenants/{id}");
        Screening(item).ShouldBe((null, true, null, null, null));
        item.GetProperty("screening").GetProperty("repeatDays").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Update_WithTheSettings_ReplacesAllThree()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "screen-update", new { connection = "simulator", approvalWaits = true, repeatDays = 30 });

        var response = await UpdateAsync(system, id, "screen-update", new { connection = (string?)null, approvalWaits = false, repeatDays = 1 });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        Screening(await GetAsync(system, $"/tenants/{id}")).ShouldBe((null, false, 1, null, null));
    }

    [Test]
    public async Task Update_WithoutTheField_LeavesTheSettings()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "screen-keep", new { connection = "simulator", approvalWaits = false, repeatDays = 366 });

        var response = await UpdateAsync(system, id, "screen-keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        Screening(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", false, 366, "NZ", "New Zealand"));
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no repeatDays", new { connection = "simulator", approvalWaits = true });
        yield return new TestCaseData("no approvalWaits", new { connection = "simulator", repeatDays = 30 });
        yield return new TestCaseData("no connection", new { approvalWaits = true, repeatDays = 30 });
        yield return new TestCaseData("approvalWaits a text", new { connection = "simulator", approvalWaits = "yes", repeatDays = 30 });
        yield return new TestCaseData("approvalWaits null", new { connection = "simulator", approvalWaits = (bool?)null, repeatDays = 30 });
        yield return new TestCaseData("repeatDays 0", new { connection = "simulator", approvalWaits = true, repeatDays = 0 });
        yield return new TestCaseData("repeatDays 367", new { connection = "simulator", approvalWaits = true, repeatDays = 367 });
        yield return new TestCaseData("repeatDays a text", new { connection = "simulator", approvalWaits = true, repeatDays = "30" });
        yield return new TestCaseData("repeatDays a fraction", new { connection = "simulator", approvalWaits = true, repeatDays = 30.5 });
        yield return new TestCaseData("connection a number", new { connection = 5, approvalWaits = true, repeatDays = 30 });
        yield return new TestCaseData("another member", new { connection = "simulator", approvalWaits = true, repeatDays = 30, other = 1 });
        yield return new TestCaseData("a text", "simulator");
        yield return new TestCaseData("a list", new[] { "simulator" });
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtScreening_OnCreateAndOnUpdate(string description, object screening)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "screen-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, screening));
        (await ScreeningErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        var update = await UpdateAsync(system, id, code, screening);
        (await ScreeningErrorsAsync(update)).ShouldBe([ShapeMessage], description);
        Screening(await GetAsync(system, $"/tenants/{id}")).ShouldBe((null, true, 30, null, null));
    }

    [TestCase("other")]
    [TestCase("Not A Name")]
    public async Task AConnectionNotConfigured_IsRefusedAtScreening_OnCreateAndOnUpdate(string connection)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "screen-unknown-" + Guid.NewGuid().ToString("N")[..8];
        var screening = new { connection, approvalWaits = true, repeatDays = 30 };

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, screening));
        (await ScreeningErrorsAsync(create)).ShouldBe([UnknownMessage]);

        var id = await CreateAsync(system, code, null);
        (await ScreeningErrorsAsync(await UpdateAsync(system, id, code, screening))).ShouldBe([UnknownMessage]);
    }

    [Test]
    public async Task AConnectionNoLongerConfigured_KeepsItsName_AndShowsNoCountry()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "screen-gone", new { connection = "simulator", approvalWaits = true, repeatDays = 30 });
        FunctionalTestSetup.WebApiServices.GetRequiredService<FakeScreeningConnections>().Unconfigured = true;

        Screening(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("simulator", true, 30, null, null));
    }

    [Test]
    public async Task ATenantAdmin_ReadsTheSettingsOnTheFirmsOwnItem()
    {
        var (tenant, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Screen Firm", "screen-firm", "tess@screen.example",
            adviserEmail: "ann@screen.example", customerEmail: "ned@screen.example");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await db.Tenants.SingleAsync(row => row.Id == tenant.Id);
            stored.SetScreening(Domain.DueDiligence.ScreeningSettings.Create("simulator", true, 30));
            await db.SaveChangesAsync();
        }

        Screening(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/screen-firm"))
            .ShouldBe(("simulator", true, 30, "NZ", "New Zealand"));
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
        var state = ScreeningConnectionState.Start("simulator");
        state.Succeeded(succeeded);
        state.Failed(ScreeningFailure.Unavailable, succeeded.AddMinutes(1));
        var other = ScreeningConnectionState.Start("not-configured");
        other.Succeeded(succeeded);
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.ScreeningConnectionStates.AddRange(state, other);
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
            "Screen Firm", "screen-firm", "tess@screen.example",
            adviserEmail: "ann@screen.example", customerEmail: "ned@screen.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@screen.example", "Password1!", "screen-firm");
        var customerToken = await TestApp.IssueAccessTokenAsync(customer);

        foreach (var token in new[] { tenantAdmin.AccessToken, adviser.AccessToken, customerToken.AccessToken })
        {
            (await TenantHttp.Send(HttpMethod.Get, ConnectionsPath, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }
}
