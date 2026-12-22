using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Advice-assignments R12, tenants R33: <c>advice</c> on the tenant routes.</summary>
[Parallelizable]
public class TenantAdviceSettingsTests : TestBase
{
    private const string ShapeMessage =
        "Advice must give assignmentNeedsAdvice as true or false and adviceMonths as a whole number from 1 to 120.";

    private static object CreateBody(string code, object? advice) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        advice
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? advice)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, advice));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(
        string systemToken, string callerToken, Guid id, string code, object? advice)
    {
        var item = await GetAsync(systemToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", callerToken, new
        {
            name = "Firm " + code,
            advice,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    private static void ShouldHave(JsonElement item, bool needsAdvice, int months)
    {
        item.TryGetProperty("advice", out var advice).ShouldBeTrue("The tenant item has no advice.");
        advice.GetRawText().ShouldBe(
            $$"""{"assignmentNeedsAdvice":{{(needsAdvice ? "true" : "false")}},"adviceMonths":{{months}}}""");
    }

    private static async Task<string[]> AdviceErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("Advice", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    [Test]
    public async Task Create_WithoutTheField_IsOff_With12Months_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "advice-default", null);

        ShouldHave(await GetAsync(system, $"/tenants/{id}"), false, 12);
        ShouldHave(await GetAsync(system, "/tenants/by-code/advice-default"), false, 12);
        ShouldHave((await GetAsync(system, "/tenants?search=advice-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id), false, 12);
    }

    [Test]
    public async Task TheSettings_AreKeptByACreate_ReplacedByAnUpdate_AndLeftByAnUpdateWithoutThem()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "advice-own", new { assignmentNeedsAdvice = true, adviceMonths = 6 });
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), true, 6);

        await ShouldBeSavedAsync(new { assignmentNeedsAdvice = false, adviceMonths = 120 });
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), false, 120);

        await ShouldBeSavedAsync(null);
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), false, 120);

        async Task ShouldBeSavedAsync(object? advice)
        {
            var response = await UpdateAsync(system, system, id, "advice-own", advice);
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        }
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no setting", new { adviceMonths = 12 });
        yield return new TestCaseData("no months", new { assignmentNeedsAdvice = true });
        yield return new TestCaseData("the setting null", new { assignmentNeedsAdvice = (bool?)null, adviceMonths = 12 });
        yield return new TestCaseData("the setting a text", new { assignmentNeedsAdvice = "true", adviceMonths = 12 });
        yield return new TestCaseData("months null", new { assignmentNeedsAdvice = true, adviceMonths = (int?)null });
        yield return new TestCaseData("months 0", new { assignmentNeedsAdvice = true, adviceMonths = 0 });
        yield return new TestCaseData("months 121", new { assignmentNeedsAdvice = true, adviceMonths = 121 });
        yield return new TestCaseData("months a text", new { assignmentNeedsAdvice = true, adviceMonths = "12" });
        yield return new TestCaseData("months a fraction", new { assignmentNeedsAdvice = true, adviceMonths = 12.5 });
        yield return new TestCaseData("another member", new { assignmentNeedsAdvice = true, adviceMonths = 12, other = 1 });
        yield return new TestCaseData("a list", new[] { "assignmentNeedsAdvice" });
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtAdvice_OnCreateAndOnUpdate(string description, object advice)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "advice-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, advice));
        (await AdviceErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        (await AdviceErrorsAsync(await UpdateAsync(system, system, id, code, advice))).ShouldBe([ShapeMessage], description);
        ShouldHave(await GetAsync(system, $"/tenants/{id}"), false, 12);
    }

    [Test]
    public async Task APersonOfTheFirm_ReadsTheSettings_AndATenantAdminCannotWriteThem()
    {
        var (tenant, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Advice Firm", "advice-firm", "tess@advice.example",
            adviserEmail: "ann@advice.example", customerEmail: "ned@advice.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@advice.example", "Password1!", "advice-firm");
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        ShouldHave(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/advice-firm"), false, 12);
        ShouldHave(await GetAsync(adviser.AccessToken, "/tenants/by-code/advice-firm"), false, 12);

        var written = await UpdateAsync(
            system, tenantAdmin.AccessToken, tenant.PublicId, "advice-firm", new { assignmentNeedsAdvice = true, adviceMonths = 6 });
        written.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await written.Content.ReadAsStringAsync());
        ShouldHave(await GetAsync(system, $"/tenants/{tenant.PublicId}"), false, 12);
    }
}
