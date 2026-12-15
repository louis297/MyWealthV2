using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Due-diligence-decision R23, R24, R44; due-diligence-enhanced R33, R39: <c>riskRatings</c> on the tenant
/// routes.</summary>
[Parallelizable]
public class TenantRiskRatingsTests : TestBase
{
    private static readonly (string Name, string Band)[] StartingList =
        [("Low", "Low"), ("Medium", "Medium"), ("High", "High")];

    private static object CreateBody(string code, object? riskRatings) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        riskRatings
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? riskRatings)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, riskRatings));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, string code, object? riskRatings)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = "Firm " + code,
            riskRatings,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    private static (string Name, string Band)[] Ratings(JsonElement item) =>
        item.GetProperty("riskRatings").EnumerateArray()
            .Select(rating => (rating.GetProperty("name").GetString()!, rating.GetProperty("band").GetString()!))
            .ToArray();

    [Test]
    public async Task Create_WithoutTheField_GivesTheStartingList_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "rated-default", null);

        Ratings(await GetAsync(system, $"/tenants/{id}")).ShouldBe(StartingList);
        Ratings(await GetAsync(system, "/tenants/by-code/rated-default")).ShouldBe(StartingList);
        Ratings((await GetAsync(system, "/tenants?search=rated-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(StartingList);
    }

    [Test]
    public async Task Create_WithAList_KeepsItInItsOrder_WithEachNameTrimmed()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "rated-own", new[]
        {
            new { name = " Standard ", band = "Low" },
            new { name = "Elevated", band = "Medium" },
            new { name = "Unacceptable", band = "High" },
            new { name = "Watch", band = "High" }
        });

        Ratings(await GetAsync(system, $"/tenants/{id}")).ShouldBe(
            [("Standard", "Low"), ("Elevated", "Medium"), ("Unacceptable", "High"), ("Watch", "High")]);
    }

    [Test]
    public async Task Update_WithAList_ReplacesIt_EvenWhenNamesChangePlaces()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "rated-update", null);

        var response = await UpdateAsync(system, id, "rated-update", new[]
        {
            new { name = "High", band = "High" },
            new { name = "Low", band = "Low" }
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        Ratings(await GetAsync(system, $"/tenants/{id}")).ShouldBe([("High", "High"), ("Low", "Low")]);
    }

    [Test]
    public async Task Update_WithoutTheField_LeavesTheList()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "rated-keep", new[] { new { name = "Only", band = "Medium" } });

        var response = await UpdateAsync(system, id, "rated-keep", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        Ratings(await GetAsync(system, $"/tenants/{id}")).ShouldBe([("Only", "Medium")]);
    }

    private static (string Name, bool RequiresEnhanced)[] Flags(JsonElement item) =>
        item.GetProperty("riskRatings").EnumerateArray()
            .Select(rating => (
                rating.GetProperty("name").GetString()!,
                rating.TryGetProperty("requiresEnhanced", out var flag) && flag.ValueKind == JsonValueKind.True))
            .ToArray();

    [Test]
    public async Task Create_WithoutTheField_MarksHighAsRequiringTheEnhancedLevel_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "flag-default", null);

        (string, bool)[] expected = [("Low", false), ("Medium", false), ("High", true)];
        Flags(await GetAsync(system, $"/tenants/{id}")).ShouldBe(expected);
        Flags(await GetAsync(system, "/tenants/by-code/flag-default")).ShouldBe(expected);
        Flags((await GetAsync(system, "/tenants?search=flag-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(expected);
    }

    [Test]
    public async Task Create_WithTheFlagLeftOutOrStated_KeepsTheBandOrTheStatedValue()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "flag-own", new object[]
        {
            new { name = "Standard", band = "Low" },
            new { name = "Watch", band = "Medium", requiresEnhanced = true },
            new { name = "High", band = "High", requiresEnhanced = false },
            new { name = "Severe", band = "High" }
        });

        Flags(await GetAsync(system, $"/tenants/{id}")).ShouldBe(
            [("Standard", false), ("Watch", true), ("High", false), ("Severe", true)]);
    }

    [Test]
    public async Task Update_WithAFlag_ReplacesIt()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "flag-update", null);

        var response = await UpdateAsync(system, id, "flag-update", new object[]
        {
            new { name = "Low", band = "Low", requiresEnhanced = true },
            new { name = "High", band = "High", requiresEnhanced = false }
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        Flags(await GetAsync(system, $"/tenants/{id}")).ShouldBe([("Low", true), ("High", false)]);
    }

    private static (string Name, int? ReviewMonths)[] Months(JsonElement item) =>
        item.GetProperty("riskRatings").EnumerateArray()
            .Select(rating => (
                rating.GetProperty("name").GetString()!,
                rating.GetProperty("reviewMonths").ValueKind == JsonValueKind.Number
                    ? rating.GetProperty("reviewMonths").GetInt32()
                    : (int?)null))
            .ToArray();

    [Test]
    public async Task Create_WithoutTheField_GivesLowNoMonths_Medium24_AndHigh12_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "months-default", null);

        (string, int?)[] expected = [("Low", null), ("Medium", 24), ("High", 12)];
        Months(await GetAsync(system, $"/tenants/{id}")).ShouldBe(expected);
        Months(await GetAsync(system, "/tenants/by-code/months-default")).ShouldBe(expected);
        Months((await GetAsync(system, "/tenants?search=months-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(expected);
    }

    [Test]
    public async Task Create_WithReviewMonthsLeftOutStatedOrNull_KeepsTheBandTheStatedValueOrNone()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "months-own", new object[]
        {
            new { name = "Standard", band = "Low" },
            new { name = "Watch", band = "Low", reviewMonths = 60 },
            new { name = "Medium", band = "Medium", reviewMonths = (int?)null },
            new { name = "High", band = "High", reviewMonths = 120 },
            new { name = "Severe", band = "High", reviewMonths = 1 },
            new { name = "Elevated", band = "Medium" }
        });

        Months(await GetAsync(system, $"/tenants/{id}")).ShouldBe(
            [("Standard", null), ("Watch", 60), ("Medium", null), ("High", 120), ("Severe", 1), ("Elevated", 24)]);
    }

    [Test]
    public async Task Update_WithReviewMonths_ReplacesThem()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "months-update", null);

        var response = await UpdateAsync(system, id, "months-update", new object[]
        {
            new { name = "Low", band = "Low", reviewMonths = 36 },
            new { name = "High", band = "High", reviewMonths = (int?)null }
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        Months(await GetAsync(system, $"/tenants/{id}")).ShouldBe([("Low", 36), ("High", null)]);
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Low", reviewMonths = 0 } })
            .SetName("NoMonths");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Low", reviewMonths = 121 } })
            .SetName("121Months");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Low", reviewMonths = "24" } })
            .SetName("MonthsThatAreAText");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Low", reviewMonths = 12.5 } })
            .SetName("MonthsThatAreAFraction");
        yield return new TestCaseData((object)Array.Empty<object>()).SetName("NoRating");
        yield return new TestCaseData((object)Enumerable.Range(1, 11).Select(i => new { name = $"R{i}", band = "Low" }).ToArray())
            .SetName("ElevenRatings");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Low" }, new { name = "LOW", band = "High" } })
            .SetName("ANameUsedTwiceInAnotherCase");
        yield return new TestCaseData((object)new[] { new { name = " ", band = "Low" } }).SetName("AnEmptyName");
        yield return new TestCaseData((object)new[] { new { name = new string('a', 51), band = "Low" } }).SetName("ANameOf51");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Extreme" } }).SetName("AnUnknownBand");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = (string?)null } }).SetName("NoBand");
        yield return new TestCaseData((object)new[] { new { name = (string?)null, band = "Low" } }).SetName("NoName");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Low", requiresEnhanced = "yes" } })
            .SetName("AFlagThatIsAText");
        yield return new TestCaseData((object)new[] { new { name = "Low", band = "Low", requiresEnhanced = 1 } })
            .SetName("AFlagThatIsANumber");
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtRiskRatings_OnCreateAndOnUpdate(object riskRatings)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "rated-" + Guid.NewGuid().ToString("N")[..8];

        var created = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, riskRatings));
        created.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialErrors(created))["RiskRatings"].ShouldBe([RiskRating.ListMessage]);

        var id = await CreateAsync(system, code, null);
        var updated = await UpdateAsync(system, id, code, riskRatings);
        updated.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialErrors(updated))["RiskRatings"].ShouldBe([RiskRating.ListMessage]);
        Ratings(await GetAsync(system, $"/tenants/{id}")).ShouldBe(StartingList);
    }

    [Test]
    public async Task ATenantAdmin_ReadsTheList_OnTheOwnFirmsItem()
    {
        var (_, _, _, tokens) = await AccountHttp.SignInTenantAdmin("Rated Read", "rated-read");

        Ratings(await GetAsync(tokens.AccessToken, "/tenants/by-code/rated-read")).ShouldBe(StartingList);
    }

    private static async Task<Dictionary<string, string[]>> CustodialErrors(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("errors").EnumerateObject()
            .ToDictionary(error => error.Name, error => error.Value.EnumerateArray().Select(item => item.GetString()!).ToArray());
    }
}
