using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Instruments;

/// <summary>Portfolio-purpose R1, R5, R6, R8 to R10: <c>PUT /instruments/{id}/asset-categories</c> and the two fields of the
/// instrument item.</summary>
[Parallelizable]
public class SetInstrumentAssetCategoriesTests : TestBase
{
    private const string RowsMessage =
        "AssetCategories must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";

    private const string NoteMessage =
        "AssetCategoryNote must be at most 500 characters, and is taken only with at least one category.";

    private const string Note = "From the fund's target mix, as its manager published it in September 2026.";

    private static readonly string Stale = Convert.ToBase64String([1, 2, 3, 4, 5, 6, 7, 8]);

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await Put(Guid.NewGuid(), accessToken: null, Body([Row("InternationalEquities", 100)], null, "x"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task Adviser_Returns403_AndNothingChanges_AndReadsBothFields()
    {
        var (tenant, admin) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(admin.AccessToken);
        await StateAsync(id, admin.AccessToken, [Row("InternationalEquities", 100)], Note);
        await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann Adviser", "ann@north.example", "Password1!", tenant.Id);
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@north.example", "Password1!", "north-advisory");

        var response = await Put(id, adviser.AccessToken, Body([], null, await RowVersion(id, adviser.AccessToken)));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ShouldState(await ReadItem(id, adviser.AccessToken), Note, ("InternationalEquities", 100));
        var list = await ReadAsync(await InstrumentHttp.Send(HttpMethod.Get, "/instruments", adviser.AccessToken));
        ShouldState(list.GetProperty("items").EnumerateArray().Single(), Note, ("InternationalEquities", 100));
    }

    [TestCase(UserRole.ComplianceOfficer)]
    [TestCase(UserRole.Customer)]
    public async Task ARoleWithNoInstrumentPermission_Returns403(UserRole role)
    {
        var tenant = await TestApp.CreateTenantAsync("Firm C", "firmc");
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Cara", "cara@firmc", "Password1!", tenant.Id);
        var person = await TestApp.CreatePersonAsync(
            role, "Dee", "dee@firmc", "Password1!", tenant.Id, role == UserRole.Customer ? adviser.Id : null);
        var tokens = await TestApp.IssueAccessTokenAsync(person);

        var response = await Put(Guid.NewGuid(), tokens.AccessToken, Body([Row("InternationalEquities", 100)], null, "x"));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task TenantAdmin_Returns204_AndTheItemShowsTheRowsInTheOrderOfTheRegulations()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);

        await StateAsync(id, tokens.AccessToken, Split(), $"  {Note} ");

        ShouldState(await ReadItem(id, tokens.AccessToken), Note,
            ("CashAndCashEquivalents", 5),
            ("NewZealandFixedInterest", 10),
            ("InternationalFixedInterest", 20),
            ("AustralasianEquities", 25),
            ("InternationalEquities", 35),
            ("ListedProperty", 5));
    }

    [Test]
    public async Task AnInstrumentNobodyCategorised_HasAnEmptyListAndNoNote()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);

        ShouldState(await ReadItem(id, tokens.AccessToken), null);
    }

    [Test]
    public async Task ASecondWrite_ReplacesTheRows_AndTheEmptyBodyClearsEverything()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        await StateAsync(id, tokens.AccessToken, Split(), Note);

        await StateAsync(id, tokens.AccessToken, [Row("Other", 30), Row("InternationalEquities", 70)], "A forestry partnership.");

        ShouldState(await ReadItem(id, tokens.AccessToken), "A forestry partnership.", ("InternationalEquities", 70), ("Other", 30));

        await StateAsync(id, tokens.AccessToken, [], null);

        ShouldState(await ReadItem(id, tokens.AccessToken), null);
        (await StoredRowsAsync(id)).ShouldBe(0);
    }

    [Test]
    public async Task TheRowVersionMoves_WhenTheBodyEqualsWhatIsStored_AndAStaleOneReturns409()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        await StateAsync(id, tokens.AccessToken, Split(), Note);
        var first = await RowVersion(id, tokens.AccessToken);

        (await Put(id, tokens.AccessToken, Body(Split(), Note, first))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await RowVersion(id, tokens.AccessToken)).ShouldNotBe(first);
        (await Put(id, tokens.AccessToken, Body([], null, first))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ShouldState(await ReadItem(id, tokens.AccessToken), Note,
            ("CashAndCashEquivalents", 5), ("NewZealandFixedInterest", 10), ("InternationalFixedInterest", 20),
            ("AustralasianEquities", 25), ("InternationalEquities", 35), ("ListedProperty", 5));
    }

    [Test]
    public async Task ADisabledInstrument_IsTaken()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        (await InstrumentHttp.Send(HttpMethod.Post, $"/instruments/{id}/disable", tokens.AccessToken,
            new { rowVersion = await RowVersion(id, tokens.AccessToken) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await StateAsync(id, tokens.AccessToken, [Row("Commodities", 100)], null);

        ShouldState(await ReadItem(id, tokens.AccessToken), null, ("Commodities", 100));
    }

    [Test]
    public async Task ARename_KeepsTheRows_AndTheWriteLeavesTheTaxAttributes()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        (await InstrumentHttp.Send(HttpMethod.Put, $"/instruments/{id}/tax-attributes", tokens.AccessToken, new
        {
            issuerCountry = "US",
            fifTreatments = new[] { new { taxYear = 2027, treatment = "Attributing", note = "Ordinary shares." } },
            rowVersion = await RowVersion(id, tokens.AccessToken)
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // R7: the issuer country is not checked against a category.
        await StateAsync(id, tokens.AccessToken, [Row("AustralasianEquities", 100)], null);
        (await InstrumentHttp.Send(HttpMethod.Put, $"/instruments/{id}", tokens.AccessToken,
            new { name = "Renamed", rowVersion = await RowVersion(id, tokens.AccessToken) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await ReadItem(id, tokens.AccessToken);
        item.GetProperty("name").GetString().ShouldBe("Renamed");
        ShouldState(item, null, ("AustralasianEquities", 100));
        item.GetProperty("issuerCountry").GetString().ShouldBe("US");
        item.GetProperty("fifTreatments").EnumerateArray().Single().GetProperty("note").GetString().ShouldBe("Ordinary shares.");
    }

    [Test]
    public async Task MissingAndUnknownFields_Return400()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        var rowVersion = await RowVersion(id, tokens.AccessToken);
        object[] rows = [Row("InternationalEquities", 100)];

        (await Errors(await Put(id, tokens.AccessToken, new { assetCategories = rows, assetCategoryNote = (string?)null })))
            .Keys.ShouldBe(["RowVersion"]);
        (await Errors(await Put(id, tokens.AccessToken, new { assetCategoryNote = (string?)null, rowVersion })))
            .Keys.ShouldBe(["AssetCategories"]);
        (await Errors(await Put(id, tokens.AccessToken, new { assetCategories = rows, rowVersion })))
            .Keys.ShouldBe(["AssetCategoryNote"]);
        (await Put(id, tokens.AccessToken, new { assetCategories = rows, assetCategoryNote = (string?)null, rowVersion, name = "Renamed" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Put(id, tokens.AccessToken, new
        {
            assetCategories = new[] { new { category = "InternationalEquities", percent = 100, note = "Extra" } },
            assetCategoryNote = (string?)null,
            rowVersion
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ShouldState(await ReadItem(id, tokens.AccessToken), null);
    }

    private static IEnumerable<TestCaseData> RefusedRows()
    {
        yield return Case("a value that is not one of the nine", Row("Bonds", 100));
        yield return Case("a value in another case", Row("internationalEquities", 100));
        yield return Case("a number", Row("5", 100));
        yield return Case("no category", Row(null, 100));
        yield return Case("no percentage", Row("InternationalEquities", null));
        yield return Case("no row", Row("InternationalEquities", 100), null);
        yield return Case("a category twice", Row("InternationalEquities", 50), Row("InternationalEquities", 50));
        yield return Case("percentages with decimals", Row("InternationalEquities", 50.5m), Row("ListedProperty", 49.5m));
        yield return Case("a percentage of 0", Row("InternationalEquities", 100), Row("ListedProperty", 0));
        yield return Case("a sum of 95", Row("InternationalEquities", 50), Row("ListedProperty", 45));

        static TestCaseData Case(string name, params object?[] rows) => new TestCaseData((object)rows).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(RefusedRows))]
    public async Task RowsThatCannotBeStored_Return400(object?[] rows)
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);

        var errors = await Errors(await Put(id, tokens.AccessToken, Body(rows, null, await RowVersion(id, tokens.AccessToken))));

        errors.Keys.ShouldBe(["AssetCategories"]);
        errors["AssetCategories"].ShouldBe([RowsMessage]);
        ShouldState(await ReadItem(id, tokens.AccessToken), null);
    }

    [Test]
    public async Task ANoteThatCannotBeStored_Returns400()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        var rowVersion = await RowVersion(id, tokens.AccessToken);

        (await Errors(await Put(id, tokens.AccessToken, Body([Row("Other", 100)], null, rowVersion))))["AssetCategoryNote"]
            .ShouldBe(["AssetCategoryNote is required when a category is Other: say what the asset is."]);
        (await Errors(await Put(id, tokens.AccessToken, Body([], "A note.", rowVersion))))["AssetCategoryNote"].ShouldBe([NoteMessage]);
        (await Errors(await Put(id, tokens.AccessToken, Body([Row("Commodities", 100)], new string('n', 501), rowVersion))))["AssetCategoryNote"]
            .ShouldBe([NoteMessage]);
    }

    [Test]
    public async Task ATenantAdminsPutOnAnotherTenantsInstrument_Returns404_AndNothingChanges_AndASystemAdminsReturns204()
    {
        var (_, north) = await InstrumentHttp.SignInTenantAdmin("North Advisory", "north-advisory", "tess@north.example");
        var (_, south) = await InstrumentHttp.SignInTenantAdmin("South Co", "south-co", "tess@south.example");
        var southId = await CreateAsync(south.AccessToken);
        var rowVersion = await RowVersion(southId, south.AccessToken);
        object[] rows = [Row("InternationalEquities", 100)];

        (await Put(southId, north.AccessToken, Body(rows, null, rowVersion))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Put(Guid.NewGuid(), north.AccessToken, Body(rows, null, Stale))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        ShouldState(await ReadItem(southId, south.AccessToken), null);
        (await RowVersion(southId, south.AccessToken)).ShouldBe(rowVersion);

        var systemAdmin = await InstrumentHttp.SignInSystemAdmin();
        (await Put(southId, systemAdmin.AccessToken, Body(rows, null, rowVersion))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldState(await ReadItem(southId, south.AccessToken), null, ("InternationalEquities", 100));
    }

    [Test]
    public async Task ADisabledTenantsTenantAdmin_Returns403()
    {
        var (tenant, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        var rowVersion = await RowVersion(id, tokens.AccessToken);
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.Tenants.SingleAsync(row => row.Id == tenant.Id)).Disable();
            await db.SaveChangesAsync();
        }

        (await Put(id, tokens.AccessToken, Body([], null, rowVersion))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static object?[] Split() =>
    [
        Row("InternationalEquities", 35),
        Row("AustralasianEquities", 25),
        Row("ListedProperty", 5),
        Row("InternationalFixedInterest", 20),
        Row("NewZealandFixedInterest", 10),
        Row("CashAndCashEquivalents", 5)
    ];

    private static object Row(string? category, decimal? percent) => new { category, percent };

    private static object Body(object?[] assetCategories, string? assetCategoryNote, string rowVersion) =>
        new { assetCategories, assetCategoryNote, rowVersion };

    private static async Task StateAsync(Guid id, string accessToken, object?[] rows, string? note)
    {
        var response = await Put(id, accessToken, Body(rows, note, await RowVersion(id, accessToken)));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static void ShouldState(JsonElement item, string? note, params (string, int)[] rows)
    {
        item.GetProperty("assetCategories").EnumerateArray()
            .Select(row => (row.GetProperty("category").GetString()!, row.GetProperty("percent").GetInt32()))
            .ShouldBe(rows);
        item.GetProperty("assetCategoryNote").GetString().ShouldBe(note);
    }

    private static async Task<int> StoredRowsAsync(Guid id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var instrumentId = await db.Instruments.IgnoreQueryFilters().Where(row => row.PublicId == id).Select(row => row.Id).SingleAsync();
        return await db.InstrumentAssetCategories.IgnoreQueryFilters().CountAsync(row => row.InstrumentId == instrumentId);
    }

    private static Task<HttpResponseMessage> Put(Guid id, string? accessToken, object body) =>
        InstrumentHttp.Send(HttpMethod.Put, $"/instruments/{id}/asset-categories", accessToken, body);

    private static async Task<Dictionary<string, string[]>> Errors(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.TryGetProperty("errors", out var errors).ShouldBeTrue(content);
        return errors.EnumerateObject()
            .ToDictionary(property => property.Name, property => property.Value.EnumerateArray().Select(item => item.GetString()!).ToArray());
    }

    private static async Task<Guid> CreateAsync(string accessToken)
    {
        var response = await InstrumentHttp.Send(HttpMethod.Post, "/instruments", accessToken,
            new { symbol = "BAL", name = "Balanced Fund", quoteCurrency = "NZD" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<string> RowVersion(Guid id, string accessToken) =>
        (await ReadItem(id, accessToken)).GetProperty("rowVersion").GetString()!;

    private static async Task<JsonElement> ReadItem(Guid id, string accessToken) =>
        await ReadAsync(await InstrumentHttp.Send(HttpMethod.Get, $"/instruments/{id}", accessToken));

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
