using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Instruments;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Portfolio-purpose R1, R13 to R15, R17, R19, R20, R26: <c>PUT /portfolios/{id}/purpose</c> and the purpose on the
/// portfolio item.</summary>
[Parallelizable]
public class SetPortfolioPurposeTests : TestBase
{
    private const string Description = "A mix of shares and bonds through four holdings, about three fifths in growth assets.";

    private const string Objective =
        "Moderate growth over ten years or more, with smaller falls in value than a portfolio of shares alone.";

    private const string ProfilesMessage =
        "SuitedProfiles must name risk profiles of the firm's current risk questionnaire, each once.";

    private static readonly string Stale = Convert.ToBase64String([1, 2, 3, 4, 5, 6, 7, 8]);

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await Put(Guid.NewGuid(), accessToken: null, Body(["Balanced"], "x"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task ANewPortfolio_HasNoPurposeStated()
    {
        var (_, tokens) = await InstrumentHttp.SignInAdviser();
        var id = await CreateAsync(tokens.AccessToken);

        ShouldStateNothing(await ItemAsync(id, tokens.AccessToken));
        (await ItemAsync(id, tokens.AccessToken)).GetProperty("purposeStatedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        (await ItemAsync(id, tokens.AccessToken)).GetProperty("purposeStatedBy").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>R20: the person of the last write, with the name as it was then. A SystemAdmin has no Tenant, and so no id.</summary>
    [Test]
    public async Task EachWrite_NamesItsPerson_AsTheyWereThen()
    {
        var (tenant, tokens) = await InstrumentHttp.SignInAdviser();
        var (ann, adviser) = (await PersonAsync("ann@north.example"), tokens.AccessToken);
        var tess = await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess Admin", "tess@north.example", "Password1!", tenant.Id);
        var system = (await InstrumentHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(adviser);

        await StateAsync(id, adviser, null, null, ["Balanced"]);
        await RenameAsync(ann.Id, "Ann Another");
        await ShouldNameAsync(ann.PublicId, "Ann Adviser");

        await StateAsync(id, (await TestApp.IssueAccessTokenAsync(tess)).AccessToken, null, null, []);
        await ShouldNameAsync(tess.PublicId, "Tess Admin");

        await StateAsync(id, system, null, "High growth.", ["Growth"]);
        await ShouldNameAsync(null, (await PersonAsync(DevelopmentIdentitySeeder.SystemAdminEmail)).Name);

        async Task ShouldNameAsync(Guid? person, string name)
        {
            var list = await RiskProfileHttp.ReadAsync(await PortfolioHttp.Send(HttpMethod.Get, "/portfolios", adviser));
            foreach (var item in new[]
                     {
                         await ItemAsync(id, adviser), await ItemAsync(id, system), list.GetProperty("items").EnumerateArray().Single()
                     })
            {
                var by = item.GetProperty("purposeStatedBy");
                by.ValueKind.ShouldBe(JsonValueKind.Object, name);
                by.GetProperty("name").GetString().ShouldBe(name);
                by.GetProperty("id").Deserialize<Guid?>().ShouldBe(person);
            }
        }
    }

    [Test]
    public async Task AnAdviser_StatesThePurpose_InTheOrderAndTheSpellingOfTheFirmsList()
    {
        var (tenant, tokens) = await InstrumentHttp.SignInAdviser();
        var id = await CreateAsync(tokens.AccessToken);
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);

        await StateAsync(id, tokens.AccessToken, $"  {Description} ", $" {Objective}  ", ["gROWTH", " Balanced ", "Conservative"]);

        var list = await RiskProfileHttp.ReadAsync(await PortfolioHttp.Send(HttpMethod.Get, "/portfolios", tokens.AccessToken));
        foreach (var item in new[] { await ItemAsync(id, tokens.AccessToken), list.GetProperty("items").EnumerateArray().Single() })
        {
            item.GetProperty("description").GetString().ShouldBe(Description);
            item.GetProperty("objective").GetString().ShouldBe(Objective);
            Suited(item).ShouldBe([("Conservative", true), ("Balanced", true), ("Growth", true)]);
            item.GetProperty("purposeStatedAt").GetDateTimeOffset().ShouldBeInRange(before, DateTimeOffset.UtcNow.AddMinutes(1));
        }

        // R14: the firm has written no questionnaire, and the write of a purpose stores none.
        (await RiskProfileHttp.StoredVersionsAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task ATenantAdmin_ReplacesThePurpose_AndOneThatClearsAllThreeIsTimedToo()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        await StateAsync(id, tokens.AccessToken, Description, Objective, ["Balanced", "Growth"]);
        var first = await RowVersionAsync(id, tokens.AccessToken);

        await StateAsync(id, tokens.AccessToken, null, "High growth.", ["Growth", "Aggressive"]);

        var item = await ItemAsync(id, tokens.AccessToken);
        item.GetProperty("description").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("objective").GetString().ShouldBe("High growth.");
        Suited(item).ShouldBe([("Growth", true), ("Aggressive", true)]);
        item.GetProperty("rowVersion").GetString().ShouldNotBe(first);

        await StateAsync(id, tokens.AccessToken, "", null, []);

        item = await ItemAsync(id, tokens.AccessToken);
        ShouldStateNothing(item);
        item.GetProperty("purposeStatedAt").ValueKind.ShouldBe(JsonValueKind.String);
    }

    [Test]
    public async Task MissingAndUnknownFields_Return400()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        var rowVersion = await RowVersionAsync(id, tokens.AccessToken);
        string[] none = [];

        (await ErrorsAsync(id, tokens, new { description = "A.", objective = "B.", suitedProfiles = none })).Keys.ShouldBe(["RowVersion"]);
        (await ErrorsAsync(id, tokens, new { objective = "B.", suitedProfiles = none, rowVersion })).Keys.ShouldBe(["Description"]);
        (await ErrorsAsync(id, tokens, new { description = "A.", suitedProfiles = none, rowVersion })).Keys.ShouldBe(["Objective"]);
        (await ErrorsAsync(id, tokens, new { description = "A.", objective = "B.", rowVersion })).Keys.ShouldBe(["SuitedProfiles"]);
        (await Put(id, tokens.AccessToken, new { description = "A.", objective = "B.", suitedProfiles = none, rowVersion, name = "Renamed" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ShouldStateNothing(await ItemAsync(id, tokens.AccessToken));
    }

    private static IEnumerable<TestCaseData> RefusedNames()
    {
        yield return Case("a name the firm does not have", "Balanced", "Steady");
        yield return Case("a profile twice", "Balanced", "balanced");
        yield return Case("an empty name", "");
        yield return Case("no name", "Balanced", null);
        yield return Case("an 11th name", [.. Enumerable.Range(1, 11).Select(number => $"Profile {number}")]);

        static TestCaseData Case(string name, params string?[] names) => new TestCaseData((object)names).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(RefusedNames))]
    public async Task SuitedProfilesThatAreNotOfTheFirmsList_Return400(string?[] names)
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);

        var errors = await ErrorsAsync(id, tokens, Body(names, await RowVersionAsync(id, tokens.AccessToken)));

        errors.Keys.ShouldBe(["SuitedProfiles"]);
        errors["SuitedProfiles"].ShouldBe([ProfilesMessage]);
        ShouldStateNothing(await ItemAsync(id, tokens.AccessToken));
    }

    [Test]
    public async Task TextsAbove1000Characters_Return400()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);

        var errors = await ErrorsAsync(id, tokens, new
        {
            description = new string('d', 1001),
            objective = new string('o', 1001),
            suitedProfiles = Array.Empty<string>(),
            rowVersion = await RowVersionAsync(id, tokens.AccessToken)
        });

        errors["Description"].ShouldBe(["Description must be at most 1000 characters."]);
        errors["Objective"].ShouldBe(["Objective must be at most 1000 characters."]);
    }

    [Test]
    public async Task AStaleRowVersion_Returns409_AndNothingChanges()
    {
        var (_, tokens) = await InstrumentHttp.SignInAdviser();
        var id = await CreateAsync(tokens.AccessToken);

        var response = await Put(id, tokens.AccessToken, Body(["Balanced"], Stale));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("stale_row_version");
        ShouldStateNothing(await ItemAsync(id, tokens.AccessToken));
    }

    [TestCase(UserRole.ComplianceOfficer)]
    [TestCase(UserRole.Customer)]
    public async Task ARoleWithNoPortfolioPermission_Returns403(UserRole role)
    {
        var tenant = await TestApp.CreateTenantAsync("Firm C", "firmc");
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Cara", "cara@firmc", "Password1!", tenant.Id);
        var person = await TestApp.CreatePersonAsync(
            role, "Dee", "dee@firmc", "Password1!", tenant.Id, role == UserRole.Customer ? adviser.Id : null);
        var tokens = await TestApp.IssueAccessTokenAsync(person);

        (await Put(Guid.NewGuid(), tokens.AccessToken, Body([], "x"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ADisabledTenantsAdviser_Returns403()
    {
        var (tenant, tokens) = await InstrumentHttp.SignInAdviser();
        var id = await CreateAsync(tokens.AccessToken);
        var rowVersion = await RowVersionAsync(id, tokens.AccessToken);
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.Tenants.SingleAsync(row => row.Id == tenant.Id)).Disable();
            await db.SaveChangesAsync();
        }

        (await Put(id, tokens.AccessToken, Body([], rowVersion))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AnotherTenantsPortfolio_Returns404_AndNothingChanges_AndASystemAdminUsesTheListOfThePortfoliosTenant()
    {
        var (_, north) = await InstrumentHttp.SignInTenantAdmin("North Advisory", "north-advisory", "tess@north.example");
        var (southTenant, south) = await InstrumentHttp.SignInTenantAdmin("South Co", "south-co", "tess@south.example");
        var southId = await CreateAsync(south.AccessToken);
        var rowVersion = await RowVersionAsync(southId, south.AccessToken);

        (await Put(southId, north.AccessToken, Body(["Balanced"], rowVersion))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Put(Guid.NewGuid(), north.AccessToken, Body(["Balanced"], rowVersion))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        ShouldStateNothing(await ItemAsync(southId, south.AccessToken));
        (await RowVersionAsync(southId, south.AccessToken)).ShouldBe(rowVersion);

        // The new list of the south firm has no "Conservative"; that of the north firm still does.
        var system = await InstrumentHttp.SignInSystemAdmin();
        await WriteQuestionnaireAsync(system, southTenant);
        (await Put(southId, system.AccessToken, Body(["Conservative"], rowVersion))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Put(southId, system.AccessToken, Body(["Aggressive"], rowVersion))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Suited(await ItemAsync(southId, system.AccessToken)).ShouldBe([("Aggressive", true)]);
    }

    [Test]
    public async Task ADisabledPortfolio_IsTaken()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        (await PortfolioHttp.Send(HttpMethod.Post, $"/portfolios/{id}/disable", tokens.AccessToken,
            new { rowVersion = await RowVersionAsync(id, tokens.AccessToken) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await StateAsync(id, tokens.AccessToken, Description, null, ["Balanced"]);

        var item = await ItemAsync(id, tokens.AccessToken);
        item.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        item.GetProperty("description").GetString().ShouldBe(Description);
    }

    [Test]
    public async Task APortfolioWithAnActiveAssignment_Returns204_AndNothingFollows()
    {
        var world = await AdviserBookWorld.CreateAsync("purpose-in-use");
        await world.AssignAsync(world.AdviserA, world.AccountA);
        var token = world.AdviserA.AccessToken;
        var assignment = await AssignmentAsync(world);
        var rebalances = await RebalancesAsync();
        var enqueued = AdviserBookWorld.Scheduler.Enqueued.Count;

        await StateAsync(world.PortfolioId, token, Description, Objective, ["Balanced"]);

        Suited(await ItemAsync(world.PortfolioId, token)).ShouldBe([("Balanced", true)]);
        (await AssignmentAsync(world)).ShouldBe(assignment);
        (await RebalancesAsync()).ShouldBe(rebalances);
        AdviserBookWorld.EnqueuedSince(enqueued).ShouldBeEmpty();
    }

    [Test]
    public async Task ANameThatLeavesTheFirmsList_StaysAndIsMarked_AndALaterWriteMustLeaveItOut()
    {
        var (tenant, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var id = await CreateAsync(tokens.AccessToken);
        await StateAsync(id, tokens.AccessToken, Description, null, ["Conservative", "Balanced", "Growth"]);
        var rowVersion = await RowVersionAsync(id, tokens.AccessToken);

        await WriteQuestionnaireAsync(await InstrumentHttp.SignInSystemAdmin(), tenant);

        var item = await ItemAsync(id, tokens.AccessToken);
        Suited(item).ShouldBe([("Balanced", true), ("Growth", true), ("Conservative", false)]);
        item.GetProperty("rowVersion").GetString().ShouldBe(rowVersion);
        (await ErrorsAsync(id, tokens, Body(["Conservative", "Balanced"], rowVersion)))["SuitedProfiles"].ShouldBe([ProfilesMessage]);

        await StateAsync(id, tokens.AccessToken, Description, null, ["Balanced"]);

        Suited(await ItemAsync(id, tokens.AccessToken)).ShouldBe([("Balanced", true)]);
    }

    private static void ShouldStateNothing(JsonElement item)
    {
        item.GetProperty("description").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("objective").ValueKind.ShouldBe(JsonValueKind.Null);
        Suited(item).ShouldBeEmpty();
    }

    private static IEnumerable<(string?, bool)> Suited(JsonElement item) => item.GetProperty("suitedProfiles").EnumerateArray()
        .Select(row => (row.GetProperty("name").GetString(), row.GetProperty("onList").GetBoolean()));

    private static object Body(string?[] suitedProfiles, string rowVersion) =>
        new { description = (string?)null, objective = (string?)null, suitedProfiles, rowVersion };

    private static async Task StateAsync(Guid id, string accessToken, string? description, string? objective, string[] suitedProfiles)
    {
        var response = await Put(id, accessToken,
            new { description, objective, suitedProfiles, rowVersion = await RowVersionAsync(id, accessToken) });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> Put(Guid id, string? accessToken, object body) =>
        PortfolioHttp.Send(HttpMethod.Put, $"/portfolios/{id}/purpose", accessToken, body);

    private static async Task<IReadOnlyDictionary<string, string[]>> ErrorsAsync(Guid id, TokenResponse tokens, object body)
    {
        var response = await Put(id, tokens.AccessToken, body);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("errors").EnumerateObject().ToDictionary(
            property => property.Name, property => property.Value.EnumerateArray().Select(entry => entry.GetString()!).ToArray());
    }

    private static Task<JsonElement> ItemAsync(Guid id, string accessToken) =>
        RiskProfileHttp.GetAsync(accessToken, $"/portfolios/{id}");

    private static async Task<string> RowVersionAsync(Guid id, string accessToken) =>
        (await ItemAsync(id, accessToken)).GetProperty("rowVersion").GetString()!;

    /// <summary>Version 2 of the firm's questionnaire: Defensive, Balanced, Growth and Aggressive.</summary>
    private static Task WriteQuestionnaireAsync(TokenResponse system, Tenant tenant) => RiskProfileHttp.Send(
            HttpMethod.Put, RiskProfileHttp.QuestionnairePath(tenant.PublicId), system.AccessToken, RiskProfileHttp.QuestionnaireBody())
        .ShouldBeAsync(HttpStatusCode.NoContent);

    private static async Task<string> AssignmentAsync(AdviserBookWorld world) => await (await PortfolioHttp.Send(
        HttpMethod.Get, $"/accounts/{world.AccountA}/portfolio", world.AdviserA.AccessToken)).Content.ReadAsStringAsync();

    private static async Task<int> RebalancesAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Rebalances.IgnoreQueryFilters().CountAsync();
    }

    private static async Task<User> PersonAsync(string email)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DomainUsers.IgnoreQueryFilters()
            .SingleAsync(row => row.Email == email);
    }

    private static async Task RenameAsync(int userId, string name)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.DomainUsers.IgnoreQueryFilters().SingleAsync(row => row.Id == userId)).ChangeName(name);
        await db.SaveChangesAsync();
    }

    private static async Task<Guid> CreateAsync(string accessToken)
    {
        var instrument = await PortfolioHttp.Send(HttpMethod.Post, "/instruments", accessToken,
            new { symbol = "AIA", name = "Auckland International Airport", quoteCurrency = "NZD" });
        instrument.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await PortfolioHttp.Send(HttpMethod.Post, "/portfolios", accessToken, new
        {
            name = "Balanced model",
            baseCurrency = "NZD",
            lines = new[] { new { instrumentId = await IdAsync(instrument), targetWeight = 100m } }
        });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await IdAsync(created);
    }

    private static async Task<Guid> IdAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }
}
