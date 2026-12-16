using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Account-monitoring R30, R33; tenants R29: <c>monitoring</c> on the tenant routes.</summary>
[Parallelizable]
public class TenantMonitoringSettingsTests : TestBase
{
    private const string ShapeMessage =
        "Monitoring must give rules as a list of PayerName, ExpectedDeposits, InAndOut, NewPayee and OwnerChange without a repeat, and its numbers within their limits.";

    private static readonly string[] FiveRules = ["PayerName", "ExpectedDeposits", "InAndOut", "NewPayee", "OwnerChange"];

    private const string Starting =
        """{"rules":["PayerName","ExpectedDeposits","InAndOut","NewPayee","OwnerChange"],"expectedDepositsPercent":{"low":200,"medium":150,"high":100},"inAndOutDays":{"low":7,"medium":14,"high":30},"inAndOutPercent":50,"newPayeeDays":{"low":7,"medium":14,"high":30}}""";

    private static object Numbers(int low, int medium, int high) => new { low, medium, high };

    private static object Monitoring(
        object? rules = null,
        object? expectedDepositsPercent = null,
        object? inAndOutDays = null,
        object? inAndOutPercent = null,
        object? newPayeeDays = null) => new
    {
        rules = rules ?? FiveRules,
        expectedDepositsPercent = expectedDepositsPercent ?? Numbers(200, 150, 100),
        inAndOutDays = inAndOutDays ?? Numbers(7, 14, 30),
        inAndOutPercent = inAndOutPercent ?? 50,
        newPayeeDays = newPayeeDays ?? Numbers(7, 14, 30)
    };

    private static object CreateBody(string code, object? monitoring) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        monitoring
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? monitoring)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, monitoring));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, string code, object? monitoring)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = "Firm " + code,
            monitoring,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    /// <summary><c>monitoring</c> of a tenant item as compact JSON, or null when the field is left out.</summary>
    private static string? MonitoringOf(JsonElement item) =>
        item.TryGetProperty("monitoring", out var monitoring) ? JsonSerializer.Serialize(monitoring) : null;

    private static async Task<string[]> MonitoringErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("Monitoring", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    [Test]
    public async Task Create_WithoutTheField_GivesTheStartingValue_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "monitoring-default", null);

        MonitoringOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe(Starting);
        MonitoringOf(await GetAsync(system, "/tenants/by-code/monitoring-default")).ShouldBe(Starting);
        MonitoringOf((await GetAsync(system, "/tenants?search=monitoring-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(Starting);
    }

    [Test]
    public async Task Create_WithTheSettings_KeepsThem_TheRulesInTheirOrder()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "monitoring-own", Monitoring(
            rules: new[] { "OwnerChange", "PayerName" },
            expectedDepositsPercent: Numbers(1000, 500, 100),
            inAndOutDays: Numbers(1, 45, 90),
            inAndOutPercent: 100,
            newPayeeDays: Numbers(90, 2, 1)));

        MonitoringOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe(
            """{"rules":["PayerName","OwnerChange"],"expectedDepositsPercent":{"low":1000,"medium":500,"high":100},"inAndOutDays":{"low":1,"medium":45,"high":90},"inAndOutPercent":100,"newPayeeDays":{"low":90,"medium":2,"high":1}}""");
    }

    [Test]
    public async Task Update_WithTheSettings_ReplacesThem_AndWithNoRule_KeepsNone()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "monitoring-update", null);

        var response = await UpdateAsync(system, id, "monitoring-update", Monitoring(rules: Array.Empty<string>(), inAndOutPercent: 1));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        MonitoringOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe(
            """{"rules":[],"expectedDepositsPercent":{"low":200,"medium":150,"high":100},"inAndOutDays":{"low":7,"medium":14,"high":30},"inAndOutPercent":1,"newPayeeDays":{"low":7,"medium":14,"high":30}}""");
    }

    [Test]
    public async Task Update_WithoutTheField_LeavesTheSettings()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "monitoring-keep", Monitoring(rules: new[] { "NewPayee" }));
        var before = MonitoringOf(await GetAsync(system, $"/tenants/{id}"));

        var response = await UpdateAsync(system, id, "monitoring-keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        MonitoringOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe(before);
        before.ShouldNotBeNull().ShouldContain("""["NewPayee"]""");
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no rules", new { expectedDepositsPercent = Numbers(200, 150, 100), inAndOutDays = Numbers(7, 14, 30), inAndOutPercent = 50, newPayeeDays = Numbers(7, 14, 30) });
        yield return new TestCaseData("no inAndOutPercent", new { rules = FiveRules, expectedDepositsPercent = Numbers(200, 150, 100), inAndOutDays = Numbers(7, 14, 30), newPayeeDays = Numbers(7, 14, 30) });
        yield return new TestCaseData("another member", new { rules = FiveRules, expectedDepositsPercent = Numbers(200, 150, 100), inAndOutDays = Numbers(7, 14, 30), inAndOutPercent = 50, newPayeeDays = Numbers(7, 14, 30), other = 1 });
        yield return new TestCaseData("a repeat", Monitoring(rules: new[] { "PayerName", "PayerName" }));
        yield return new TestCaseData("the rule of a person", Monitoring(rules: new[] { "RaisedByPerson" }));
        yield return new TestCaseData("an unknown rule", Monitoring(rules: new[] { "LargeAmount" }));
        yield return new TestCaseData("a rule in another case", Monitoring(rules: new[] { "payername" }));
        yield return new TestCaseData("rules a text", Monitoring(rules: "PayerName"));
        yield return new TestCaseData("a percent of 99", Monitoring(expectedDepositsPercent: Numbers(99, 150, 100)));
        yield return new TestCaseData("a percent of 1001", Monitoring(expectedDepositsPercent: Numbers(200, 150, 1001)));
        yield return new TestCaseData("days of 0", Monitoring(inAndOutDays: Numbers(0, 14, 30)));
        yield return new TestCaseData("days of 91", Monitoring(newPayeeDays: Numbers(7, 91, 30)));
        yield return new TestCaseData("inAndOutPercent 0", Monitoring(inAndOutPercent: 0));
        yield return new TestCaseData("inAndOutPercent 101", Monitoring(inAndOutPercent: 101));
        yield return new TestCaseData("inAndOutPercent a fraction", Monitoring(inAndOutPercent: 50.5));
        yield return new TestCaseData("inAndOutPercent a text", Monitoring(inAndOutPercent: "50"));
        yield return new TestCaseData("a band missing", Monitoring(inAndOutDays: new { low = 7, medium = 14 }));
        yield return new TestCaseData("a band more", Monitoring(newPayeeDays: new { low = 7, medium = 14, high = 30, extreme = 60 }));
        yield return new TestCaseData("bands as a list", Monitoring(expectedDepositsPercent: new[] { 200, 150, 100 }));
        yield return new TestCaseData("a list", new[] { "PayerName" });
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtMonitoring_OnCreateAndOnUpdate(string description, object monitoring)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "monitoring-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, monitoring));
        (await MonitoringErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        var update = await UpdateAsync(system, id, code, monitoring);
        (await MonitoringErrorsAsync(update)).ShouldBe([ShapeMessage], description);
        MonitoringOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe(Starting);
    }

    [Test]
    public async Task ATenantAdmin_ReadsTheSettingsOnTheFirmsOwnItem_AndAnAdvisersItemHasNoSuchField()
    {
        var (_, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Monitoring Firm", "monitoring-firm", "tess@monitoring.example",
            adviserEmail: "ann@monitoring.example", customerEmail: "ned@monitoring.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@monitoring.example", "Password1!", "monitoring-firm");

        MonitoringOf(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/monitoring-firm")).ShouldBe(Starting);

        var adviserItem = await GetAsync(adviser.AccessToken, "/tenants/by-code/monitoring-firm");
        MonitoringOf(adviserItem).ShouldBeNull();
        adviserItem.TryGetProperty("review", out _).ShouldBeTrue();
    }
}
