using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Advice-review R34, R42; tenants R37: <c>adviceReview</c> on the tenant routes.</summary>
[Parallelizable]
public class TenantAdviceReviewSettingsTests : TestBase
{
    private const string ShapeMessage =
        "AdviceReview must give reviewMonths and riskProfileMonths as null or a number from 1 to 120, and kinds as a list of FactFindChanged, RiskProfileChanged, SuitedProfilesChanged, PortfolioWeightsChanged and AssignedWithoutAdvice without a repeat.";

    private static readonly string[] Three = ["FactFindChanged", "RiskProfileChanged", "SuitedProfilesChanged"];

    private static readonly string[] Five = [.. Three, "PortfolioWeightsChanged", "AssignedWithoutAdvice"];

    private static object CreateBody(string code, object? adviceReview) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        adviceReview
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? adviceReview)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, adviceReview));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, string code, object? adviceReview)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = "Firm " + code,
            adviceReview,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    private static void ShouldBe(JsonElement item, int? reviewMonths, int? riskProfileMonths, string[] kinds)
    {
        item.TryGetProperty("adviceReview", out var settings).ShouldBeTrue();
        settings.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["reviewMonths", "riskProfileMonths", "kinds"], ignoreOrder: true);
        Months(settings.GetProperty("reviewMonths")).ShouldBe(reviewMonths);
        Months(settings.GetProperty("riskProfileMonths")).ShouldBe(riskProfileMonths);
        settings.GetProperty("kinds").EnumerateArray().Select(kind => kind.GetString()!).ShouldBe(kinds);
    }

    private static int? Months(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();

    private static async Task<string[]> ErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("AdviceReview", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    [Test]
    public async Task Create_WithoutTheField_GivesTheStartingValues_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "advicereview-default", null);

        ShouldBe(await GetAsync(system, $"/tenants/{id}"), 12, 36, Three);
        ShouldBe(await GetAsync(system, "/tenants/by-code/advicereview-default"), 12, 36, Three);
        ShouldBe((await GetAsync(system, "/tenants?search=advicereview-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id), 12, 36, Three);
    }

    [Test]
    public async Task Create_WithTheSettings_KeepsThem_InTheOrderOfTheKinds()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "advicereview-own",
            new { reviewMonths = 1, riskProfileMonths = 120, kinds = Enumerable.Reverse(Five) });

        ShouldBe(await GetAsync(system, $"/tenants/{id}"), 1, 120, Five);
    }

    [Test]
    public async Task Update_WithTheSettings_ReplacesAllThree_AlsoWithNone()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "advicereview-update", null);

        var response = await UpdateAsync(system, id, "advicereview-update",
            new { reviewMonths = (int?)null, riskProfileMonths = (int?)null, kinds = Array.Empty<string>() });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        ShouldBe(await GetAsync(system, $"/tenants/{id}"), null, null, []);
    }

    [Test]
    public async Task Update_WithoutTheField_OrWithNull_LeavesTheSettings_AndTheOtherAdviceSettings()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "advicereview-keep",
            new { reviewMonths = 24, riskProfileMonths = 48, kinds = new[] { "AssignedWithoutAdvice" } });
        var before = await GetAsync(system, $"/tenants/{id}");

        var response = await UpdateAsync(system, id, "advicereview-keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var after = await GetAsync(system, $"/tenants/{id}");
        ShouldBe(after, 24, 48, ["AssignedWithoutAdvice"]);
        after.GetProperty("advice").GetRawText().ShouldBe(before.GetProperty("advice").GetRawText());
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no review months", new { riskProfileMonths = 36, kinds = Three });
        yield return new TestCaseData("no risk profile months", new { reviewMonths = 12, kinds = Three });
        yield return new TestCaseData("no kinds", new { reviewMonths = 12, riskProfileMonths = 36 });
        yield return new TestCaseData("another member", new { reviewMonths = 12, riskProfileMonths = 36, kinds = Three, other = 1 });
        yield return new TestCaseData("review months 0", new { reviewMonths = 0, riskProfileMonths = 36, kinds = Three });
        yield return new TestCaseData("review months 121", new { reviewMonths = 121, riskProfileMonths = 36, kinds = Three });
        yield return new TestCaseData("risk profile months 0", new { reviewMonths = 12, riskProfileMonths = 0, kinds = Three });
        yield return new TestCaseData("risk profile months 121", new { reviewMonths = 12, riskProfileMonths = 121, kinds = Three });
        yield return new TestCaseData("months a text", new { reviewMonths = "12", riskProfileMonths = 36, kinds = Three });
        yield return new TestCaseData("months a fraction", new { reviewMonths = 12, riskProfileMonths = 36.5, kinds = Three });
        yield return new TestCaseData("a repeat", new { reviewMonths = 12, riskProfileMonths = 36, kinds = new[] { "FactFindChanged", "FactFindChanged" } });
        yield return new TestCaseData("a kind no firm names", new { reviewMonths = 12, riskProfileMonths = 36, kinds = new[] { "AdviceNotInForce" } });
        yield return new TestCaseData("an unknown name", new { reviewMonths = 12, riskProfileMonths = 36, kinds = new[] { "Address" } });
        yield return new TestCaseData("a name in another case", new { reviewMonths = 12, riskProfileMonths = 36, kinds = new[] { "factFindChanged" } });
        yield return new TestCaseData("a kind that is a number", new { reviewMonths = 12, riskProfileMonths = 36, kinds = new[] { 1 } });
        yield return new TestCaseData("kinds null", new { reviewMonths = 12, riskProfileMonths = 36, kinds = (string[]?)null });
        yield return new TestCaseData("kinds a text", new { reviewMonths = 12, riskProfileMonths = 36, kinds = "FactFindChanged" });
        yield return new TestCaseData("a list", Three);
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtAdviceReview_OnCreateAndOnUpdate(string description, object adviceReview)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "advicereview-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, adviceReview));
        (await ErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        var update = await UpdateAsync(system, id, code, adviceReview);
        (await ErrorsAsync(update)).ShouldBe([ShapeMessage], description);
        ShouldBe(await GetAsync(system, $"/tenants/{id}"), 12, 36, Three);
    }

    [Test]
    public async Task ATenantAdminAndAnAdviser_ReadTheSettingsOnTheFirmsOwnItem()
    {
        var (_, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Advice Review Firm", "advicereview-firm", "tess@advicereview.example",
            adviserEmail: "ann@advicereview.example", customerEmail: "ned@advicereview.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@advicereview.example", "Password1!", "advicereview-firm");

        ShouldBe(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/advicereview-firm"), 12, 36, Three);
        ShouldBe(await GetAsync(adviser.AccessToken, "/tenants/by-code/advicereview-firm"), 12, 36, Three);
    }
}
