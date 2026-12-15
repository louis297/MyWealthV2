using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Due-diligence-review R30, R42; tenants R27: <c>review</c> on the tenant routes.</summary>
[Parallelizable]
public class TenantReviewSettingsTests : TestBase
{
    private const string ShapeMessage =
        "Review must give changes as a list of TaxResidencyChanged and BankAccountName without a repeat, and enhancedReviewMonths as null or a number from 1 to 120.";

    private static readonly string[] BothChanges = ["TaxResidencyChanged", "BankAccountName"];

    private static object CreateBody(string code, object? review) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        review
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? review)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, review));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, string code, object? review)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = "Firm " + code,
            review,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    /// <summary>The changes and the months of <c>review</c> on a tenant item, or nothing when it is missing.</summary>
    private static (string[] Changes, int? Months)? Review(JsonElement item)
    {
        if (!item.TryGetProperty("review", out var review) || review.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        review.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["changes", "enhancedReviewMonths"], ignoreOrder: true);
        return (
            review.GetProperty("changes").EnumerateArray().Select(change => change.GetString()!).ToArray(),
            review.GetProperty("enhancedReviewMonths").ValueKind == JsonValueKind.Number
                ? review.GetProperty("enhancedReviewMonths").GetInt32()
                : null);
    }

    private static async Task<string[]> ReviewErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("Review", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    private static void ShouldBe((string[] Changes, int? Months)? actual, string[] changes, int? months)
    {
        actual.ShouldNotBeNull();
        actual.Value.Changes.ShouldBe(changes);
        actual.Value.Months.ShouldBe(months);
    }

    [Test]
    public async Task Create_WithoutTheField_NamesBothChanges_And12Months_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "review-default", null);

        ShouldBe(Review(await GetAsync(system, $"/tenants/{id}")), BothChanges, 12);
        ShouldBe(Review(await GetAsync(system, "/tenants/by-code/review-default")), BothChanges, 12);
        ShouldBe(Review((await GetAsync(system, "/tenants?search=review-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)), BothChanges, 12);
    }

    [Test]
    public async Task Create_WithTheSettings_KeepsThem_InTheOrderOfTheKinds()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "review-own",
            new { changes = new[] { "BankAccountName", "TaxResidencyChanged" }, enhancedReviewMonths = 6 });

        ShouldBe(Review(await GetAsync(system, $"/tenants/{id}")), BothChanges, 6);
    }

    [Test]
    public async Task Create_WithNoChangeAndNoMonths_KeepsThem()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "review-none", new { changes = Array.Empty<string>(), enhancedReviewMonths = (int?)null });

        var item = await GetAsync(system, $"/tenants/{id}");
        ShouldBe(Review(item), [], null);
        item.GetProperty("review").GetProperty("enhancedReviewMonths").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Update_WithTheSettings_ReplacesBoth()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "review-update", null);

        var response = await UpdateAsync(system, id, "review-update",
            new { changes = new[] { "TaxResidencyChanged" }, enhancedReviewMonths = 120 });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        ShouldBe(Review(await GetAsync(system, $"/tenants/{id}")), ["TaxResidencyChanged"], 120);
    }

    [Test]
    public async Task Update_WithoutTheField_OrWithNull_LeavesTheSettings()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "review-keep", new { changes = new[] { "BankAccountName" }, enhancedReviewMonths = 1 });

        var response = await UpdateAsync(system, id, "review-keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        ShouldBe(Review(await GetAsync(system, $"/tenants/{id}")), ["BankAccountName"], 1);
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no changes", new { enhancedReviewMonths = 12 });
        yield return new TestCaseData("no months", new { changes = BothChanges });
        yield return new TestCaseData("a repeat", new { changes = new[] { "BankAccountName", "BankAccountName" }, enhancedReviewMonths = 12 });
        yield return new TestCaseData("another kind", new { changes = new[] { "ScheduledReview" }, enhancedReviewMonths = 12 });
        yield return new TestCaseData("an unknown name", new { changes = new[] { "Address" }, enhancedReviewMonths = 12 });
        yield return new TestCaseData("a name in another case", new { changes = new[] { "bankaccountname" }, enhancedReviewMonths = 12 });
        yield return new TestCaseData("a change that is a number", new { changes = new[] { 1 }, enhancedReviewMonths = 12 });
        yield return new TestCaseData("changes null", new { changes = (string[]?)null, enhancedReviewMonths = 12 });
        yield return new TestCaseData("changes a text", new { changes = "BankAccountName", enhancedReviewMonths = 12 });
        yield return new TestCaseData("months 0", new { changes = BothChanges, enhancedReviewMonths = 0 });
        yield return new TestCaseData("months 121", new { changes = BothChanges, enhancedReviewMonths = 121 });
        yield return new TestCaseData("months a text", new { changes = BothChanges, enhancedReviewMonths = "12" });
        yield return new TestCaseData("months a fraction", new { changes = BothChanges, enhancedReviewMonths = 12.5 });
        yield return new TestCaseData("another member", new { changes = BothChanges, enhancedReviewMonths = 12, other = 1 });
        yield return new TestCaseData("a list", new[] { "BankAccountName" });
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtReview_OnCreateAndOnUpdate(string description, object review)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "review-shape-" + Guid.NewGuid().ToString("N")[..8];

        var create = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, review));
        (await ReviewErrorsAsync(create)).ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        var update = await UpdateAsync(system, id, code, review);
        (await ReviewErrorsAsync(update)).ShouldBe([ShapeMessage], description);
        ShouldBe(Review(await GetAsync(system, $"/tenants/{id}")), BothChanges, 12);
    }

    [Test]
    public async Task ATenantAdminAndAnAdviser_ReadTheSettingsOnTheFirmsOwnItem()
    {
        var (_, _, _, tenantAdmin) = await AccountHttp.SignInTenantAdmin(
            "Review Firm", "review-firm", "tess@review.example",
            adviserEmail: "ann@review.example", customerEmail: "ned@review.example");
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@review.example", "Password1!", "review-firm");

        ShouldBe(Review(await GetAsync(tenantAdmin.AccessToken, "/tenants/by-code/review-firm")), BothChanges, 12);
        ShouldBe(Review(await GetAsync(adviser.AccessToken, "/tenants/by-code/review-firm")), BothChanges, 12);
    }
}
