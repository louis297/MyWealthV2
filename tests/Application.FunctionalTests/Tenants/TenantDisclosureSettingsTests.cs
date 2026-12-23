using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Advice-disclosure R30: <c>disclosure</c> on the tenant routes.</summary>
[Parallelizable]
public class TenantDisclosureSettingsTests : TestBase
{
    private const string ShapeMessage = "Disclosure must give adviceNeedsDisclosure as true or false.";

    [Test]
    public async Task Create_WithoutTheField_IsOff_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "disclosure-default", null);

        ShouldHave(await GetAsync(system, $"/tenants/{id}"), false);
        ShouldHave(await GetAsync(system, "/tenants/by-code/disclosure-default"), false);
        ShouldHave((await GetAsync(system, "/tenants?search=disclosure-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id), false);
    }

    [Test]
    public async Task TheSetting_IsKeptByACreate_ReplacedByAnUpdate_AndLeftByAnUpdateWithoutIt()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "disclosure-own", new { adviceNeedsDisclosure = true });
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), true);

        await ShouldBeSavedAsync(null);
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), true);

        await ShouldBeSavedAsync(null, new { assignmentNeedsAdvice = true, adviceMonths = 6 });
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), true);

        await ShouldBeSavedAsync(new { adviceNeedsDisclosure = false });
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), false);

        async Task ShouldBeSavedAsync(object? disclosure, object? advice = null)
        {
            var response = await UpdateAsync(system, system, id, "disclosure-own", disclosure, advice);
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        }
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no setting", new { });
        yield return new TestCaseData("the setting null", new { adviceNeedsDisclosure = (bool?)null });
        yield return new TestCaseData("the setting a text", new { adviceNeedsDisclosure = "true" });
        yield return new TestCaseData("the setting a number", new { adviceNeedsDisclosure = 1 });
        yield return new TestCaseData("another member", new { adviceNeedsDisclosure = true, other = 1 });
        yield return new TestCaseData("a list", new[] { "adviceNeedsDisclosure" });
        yield return new TestCaseData("a boolean", true);
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtDisclosure_OnCreateAndOnUpdate(string description, object disclosure)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "disclosure-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, disclosure));
        (await DisclosureErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        (await DisclosureErrorsAsync(await UpdateAsync(system, system, id, code, disclosure))).ShouldBe([ShapeMessage], description);
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), false);
    }

    [Test]
    public async Task APersonOfTheFirm_ReadsTheSetting_AndATenantAdminCannotWriteIt()
    {
        var (tenant, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Disclosure Firm", "disclosure-firm", "tess@disclosure.example",
            adviserEmail: "ann@disclosure.example", customerEmail: "ned@disclosure.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@disclosure.example", "Password1!", "disclosure-firm");
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        ShouldHave(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/disclosure-firm"), false);
        ShouldHave(await GetAsync(adviser.AccessToken, "/tenants/by-code/disclosure-firm"), false);

        var written = await UpdateAsync(
            system, tenantAdmin.AccessToken, tenant.PublicId, "disclosure-firm", new { adviceNeedsDisclosure = true });
        written.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await written.Content.ReadAsStringAsync());
        ShouldHave(await GetAsync(system, $"/tenants/{tenant.PublicId}"), false);
    }

    private static object CreateBody(string code, object? disclosure) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        disclosure
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? disclosure)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, disclosure));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(
        string systemToken, string callerToken, Guid id, string code, object? disclosure, object? advice = null)
    {
        var item = await GetAsync(systemToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", callerToken, new
        {
            name = "Firm " + code,
            disclosure,
            advice,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    private static void ShouldHave(JsonElement item, bool needsDisclosure)
    {
        item.TryGetProperty("disclosure", out var disclosure).ShouldBeTrue("The tenant item has no disclosure.");
        disclosure.GetRawText().ShouldBe($$"""{"adviceNeedsDisclosure":{{(needsDisclosure ? "true" : "false")}}}""");
    }

    private static async Task<string[]> DisclosureErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("Disclosure", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }
}
