using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Due-diligence-file-and-register R11, R12: <c>recordKeeping</c> on the tenant routes.</summary>
[Parallelizable]
public class TenantRecordKeepingSettingsTests : TestBase
{
    private const string ShapeMessage =
        "RecordKeeping must give retentionYears from 5 to 50 and reviewOverdueDays from 1 to 365.";

    private const string Starting = """{"retentionYears":5,"reviewOverdueDays":30}""";

    private static object CreateBody(string code, object? recordKeeping) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        recordKeeping
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? recordKeeping)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, recordKeeping));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, string code, object? recordKeeping)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = "Firm " + code,
            recordKeeping,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    /// <summary><c>recordKeeping</c> of a tenant item as compact JSON, or null when the field is left out.</summary>
    private static string? RecordKeepingOf(JsonElement item) =>
        item.TryGetProperty("recordKeeping", out var recordKeeping) ? JsonSerializer.Serialize(recordKeeping) : null;

    private static async Task<string[]> ErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("RecordKeeping", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    [Test]
    public async Task Create_WithoutTheField_GivesTheStartingValue_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "keeping-default", null);

        RecordKeepingOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe(Starting);
        RecordKeepingOf(await GetAsync(system, "/tenants/by-code/keeping-default")).ShouldBe(Starting);
        RecordKeepingOf((await GetAsync(system, "/tenants?search=keeping-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(Starting);
    }

    [Test]
    public async Task Create_WithTheSettings_KeepsThem()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "keeping-own", new { retentionYears = 50, reviewOverdueDays = 1 });

        RecordKeepingOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe("""{"retentionYears":50,"reviewOverdueDays":1}""");
    }

    [Test]
    public async Task Update_WithTheSettings_ReplacesThem()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "keeping-update", null);

        var response = await UpdateAsync(system, id, "keeping-update", new { RetentionYears = 7, reviewoverduedays = 365 });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        RecordKeepingOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe("""{"retentionYears":7,"reviewOverdueDays":365}""");
    }

    [Test]
    public async Task Update_WithoutTheField_LeavesTheSettings()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "keeping-keep", new { retentionYears = 10, reviewOverdueDays = 60 });

        var response = await UpdateAsync(system, id, "keeping-keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        RecordKeepingOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe("""{"retentionYears":10,"reviewOverdueDays":60}""");
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no reviewOverdueDays", new { retentionYears = 5 });
        yield return new TestCaseData("no retentionYears", new { reviewOverdueDays = 30 });
        yield return new TestCaseData("another member", new { retentionYears = 5, reviewOverdueDays = 30, other = 1 });
        yield return new TestCaseData("4 years", new { retentionYears = 4, reviewOverdueDays = 30 });
        yield return new TestCaseData("51 years", new { retentionYears = 51, reviewOverdueDays = 30 });
        yield return new TestCaseData("0 days", new { retentionYears = 5, reviewOverdueDays = 0 });
        yield return new TestCaseData("366 days", new { retentionYears = 5, reviewOverdueDays = 366 });
        yield return new TestCaseData("a fraction", new { retentionYears = 5.5, reviewOverdueDays = 30 });
        yield return new TestCaseData("a text", new { retentionYears = "5", reviewOverdueDays = 30 });
        yield return new TestCaseData("a null member", new { retentionYears = (int?)null, reviewOverdueDays = 30 });
        yield return new TestCaseData("a list", new[] { 5, 30 });
        yield return new TestCaseData("a number", 5);
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtRecordKeeping_OnCreateAndOnUpdate(string description, object recordKeeping)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "keeping-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, recordKeeping));
        (await ErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        var update = await UpdateAsync(system, id, code, recordKeeping);
        (await ErrorsAsync(update)).ShouldBe([ShapeMessage], description);
        RecordKeepingOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe(Starting);
    }

    [Test]
    public async Task ATenantAdminAndAnAdviser_ReadTheSettingsOnTheFirmsOwnItem()
    {
        var (_, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Keeping Firm", "keeping-firm", "tess@keeping.example",
            adviserEmail: "ann@keeping.example", customerEmail: "ned@keeping.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@keeping.example", "Password1!", "keeping-firm");

        RecordKeepingOf(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/keeping-firm")).ShouldBe(Starting);
        RecordKeepingOf(await GetAsync(adviser.AccessToken, "/tenants/by-code/keeping-firm")).ShouldBe(Starting);
    }
}
