using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Disclosure;

/// <summary>The routes of docs/features/advice-disclosure.md §8, with the texts of its §1.1, which are invented.</summary>
internal static class DisclosureHttp
{
    public const string FeesText =
        "We charge no fee for the advice itself. If you open an account with us you pay our advisory fee on the value of the account.";

    public const string FeeChange =
        "Our advisory fee on the first $500,000 rises from 1.00 % to 1.10 % a year from 1 April 2027.";

    /// <summary>§1.1: the firm states no reliability event.</summary>
    public static readonly string[] Six = ["Products", "Limits", "Fees", "Conflicts", "Complaints", "Duties"];

    public static string StatementPath(Guid tenantId) => $"/tenants/{tenantId}/disclosure-statement";

    public static string StatementPath(Guid tenantId, int number) => $"{StatementPath(tenantId)}/versions/{number}";

    public static string AdviserPath(Guid adviserId) => $"/users/advisers/{adviserId}/adviser-statement";

    public static string AdviserPath(Guid adviserId, int number) => $"{AdviserPath(adviserId)}/versions/{number}";

    public static string LinesPath(Guid customerId) => $"/users/customers/{customerId}/disclosures";

    public static string LinePath(Guid customerId, Guid lineId) => $"{LinesPath(customerId)}/{lineId}";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    public static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    /// <summary>The text of §1.1 of a section.</summary>
    public static string TextOf(string section) => section switch
    {
        "Products" => "We give advice on our own model portfolios of listed shares and funds, held in an account with us.",
        "Limits" => "We give no advice on insurance, loans, KiwiSaver funds or property.",
        "Reliability" => "The regulator censured us on 1 March 2026.",
        "Fees" => FeesText,
        "Conflicts" => "We earn our advisory fee only on money that is held with us, so we gain when you invest with us.",
        "Complaints" => "Tell your adviser, or write to complaints@firm.example. We answer within 2 working days.",
        "Duties" => "We and our advisers must put your interests first, and exercise care, diligence and skill.",
        _ => throw new ArgumentOutOfRangeException(nameof(section), section, "Not a section.")
    };

    /// <summary>A write of a statement: <paramref name="sections"/> with their texts, the six of §1.1 when none is named.</summary>
    public static JsonObject StatementBody(
        int? replaces, string[]? sections = null, string[]? materialChanges = null, string? changeNote = null) => new()
    {
        ["replaces"] = replaces,
        ["sections"] = new JsonArray((sections ?? Six)
            .Select(section => (JsonNode)new JsonObject { ["section"] = section, ["text"] = TextOf(section) }).ToArray()),
        ["materialChanges"] = new JsonArray((materialChanges ?? []).Select(section => (JsonNode)section).ToArray()),
        ["changeNote"] = changeNote
    };

    public static Task<HttpResponseMessage> PutStatementAsync(string? accessToken, Guid tenantId, JsonObject body) =>
        Send(HttpMethod.Put, StatementPath(tenantId), accessToken, body);

    /// <summary>Writes a version of the statement as a SystemAdmin.</summary>
    public static async Task WriteStatementAsync(
        Guid tenantId, int replaces, string[]? sections = null, string[]? materialChanges = null, string? changeNote = null)
    {
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await PutStatementAsync(system, tenantId, StatementBody(replaces, sections, materialChanges, changeNote))
            .ShouldBeAsync(HttpStatusCode.NoContent);
    }

    public static JsonObject AdviserBody(
        int? replaces, bool financialAdviser = true, string? reliability = null, bool material = true) => new()
    {
        ["replaces"] = replaces,
        ["financialAdviser"] = financialAdviser,
        ["reliability"] = reliability,
        ["material"] = material
    };

    public static Task<HttpResponseMessage> PutAdviserAsync(string? accessToken, Guid adviserId, JsonObject body) =>
        Send(HttpMethod.Put, AdviserPath(adviserId), accessToken, body);

    /// <summary>Writes a version of what the firm states about an Adviser.</summary>
    public static Task WriteAdviserAsync(
        string accessToken, Guid adviserId, int replaces, bool financialAdviser = true, string? reliability = null,
        bool material = true) =>
        PutAdviserAsync(accessToken, adviserId, AdviserBody(replaces, financialAdviser, reliability, material))
            .ShouldBeAsync(HttpStatusCode.NoContent);

    /// <summary>The current day in New Zealand, on which the versions of a test are written. It is the UTC day or the day after,
    /// so a line may always name it.</summary>
    public static DateOnly Today => DateOnly.FromDateTime(NewZealandTime.Local(DateTimeOffset.UtcNow)!.Value);

    /// <summary>The latest day a person may type, the day after the current UTC day.</summary>
    public static DateOnly LatestDay => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

    /// <summary>A line of <paramref name="sections"/> of a version, and of the statement of an Adviser when one is named.</summary>
    public static JsonObject LineBody(
        string[] sections, int? statementVersion = 1, Guid? adviserId = null, int? adviserVersion = null, DateOnly? givenOn = null) => new()
    {
        ["givenOn"] = $"{givenOn ?? Today:yyyy-MM-dd}",
        ["channel"] = "Email",
        ["inWriting"] = true,
        ["statementVersion"] = statementVersion,
        ["sections"] = new JsonArray(sections.Select(section => (JsonNode)section).ToArray()),
        ["adviserId"] = adviserId,
        ["adviserVersion"] = adviserVersion,
        ["note"] = null
    };

    public static Task<HttpResponseMessage> PostLineAsync(string? accessToken, Guid customerId, JsonObject body) =>
        Send(HttpMethod.Post, LinesPath(customerId), accessToken, body);

    /// <summary>Records a line and returns its id.</summary>
    public static async Task<Guid> RecordAsync(string accessToken, Guid customerId, JsonObject body)
    {
        var response = await PostLineAsync(accessToken, customerId, body);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        Names(json.RootElement).ShouldBe(["id"]);
        var id = json.RootElement.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldEndWith(LinePath(customerId, id));
        return id;
    }

    /// <summary>A firm with version 1 of its statement and of its Adviser's.</summary>
    public static async Task<NominatedWorld> WrittenAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await WriteStatementAsync(world.Tenant.PublicId, 0);
        await WriteAdviserAsync(world.TenantAdmin.AccessToken, world.Adviser.PublicId, 0, reliability: "Censured on 1 March 2026.");
        return world;
    }

    public static string[] Names(JsonElement item) => item.EnumerateObject().Select(property => property.Name).ToArray();

    /// <summary>The value of <paramref name="field"/> of each entry of a list.</summary>
    public static string?[] Column(JsonElement list, string field) => list.EnumerateArray()
        .Select(row => row.GetProperty(field))
        .Select(value => value.ValueKind == JsonValueKind.Null ? null : value.ToString())
        .ToArray();

    public static string?[] Texts(JsonElement list) => list.EnumerateArray().Select(row => row.GetString()).ToArray();

    /// <summary>How many rows of <typeparamref name="T"/> the Tenant has.</summary>
    public static async Task<int> StoredAsync<T>(int tenantId) where T : class
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Set<T>().IgnoreQueryFilters().CountAsync(row => EF.Property<int>(row, "TenantId") == tenantId);
    }

    /// <summary>08:00 or 09:00 on <paramref name="day"/> in New Zealand, which is 20:00 on the day before in UTC.</summary>
    public static DateTimeOffset MorningOf(DateOnly day) => new(day.AddDays(-1).ToDateTime(new TimeOnly(20, 0)), TimeSpan.Zero);

    /// <summary>15:00 or 16:00 on <paramref name="day"/> in New Zealand, which is the same day in UTC.</summary>
    private static DateTimeOffset AfternoonOf(DateOnly day) => new(day.ToDateTime(new TimeOnly(3, 0)), TimeSpan.Zero);

    /// <summary>Moves the day a version of the statement was written, straight in the database, as if time had passed.</summary>
    public static Task WrittenOnAsync(int tenantId, int number, DateOnly day) => WrittenAtAsync(tenantId, number, AfternoonOf(day));

    /// <summary>The same, to a moment.</summary>
    public static async Task WrittenAtAsync(int tenantId, int number, DateTimeOffset at)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.DisclosureStatementVersions.IgnoreQueryFilters()
                .Where(version => version.TenantId == tenantId && version.Number == number)
                .ExecuteUpdateAsync(update => update.SetProperty(version => version.Created, at)))
            .ShouldBe(1);
    }

    /// <summary>The same for the statement of an Adviser.</summary>
    public static Task AdviserWrittenOnAsync(int adviserId, int number, DateOnly day) =>
        AdviserWrittenAtAsync(adviserId, number, AfternoonOf(day));

    /// <summary>The same, to a moment.</summary>
    public static async Task AdviserWrittenAtAsync(int adviserId, int number, DateTimeOffset at)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.AdviserStatementVersions.IgnoreQueryFilters()
                .Where(version => version.AdviserId == adviserId && version.Number == number)
                .ExecuteUpdateAsync(update => update.SetProperty(version => version.WrittenAt, at)))
            .ShouldBe(1);
    }

    public static Task RenameAsync(Guid personId, string name) => ChangeAsync(personId, person => person.ChangeName(name));

    public static Task DisableAsync(Guid personId) => ChangeAsync(personId, person => person.Disable());

    /// <summary>Assigns the Customer to another Adviser.</summary>
    public static Task ReassignAsync(Guid customerId, int adviserId) =>
        ChangeAsync(customerId, person => person.ReassignAdviser(adviserId));

    public static async Task<Guid> PublicIdAsync(int personId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.IgnoreQueryFilters().Where(user => user.Id == personId).Select(user => user.PublicId).SingleAsync();
    }

    private static async Task ChangeAsync(Guid personId, Action<User> change)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        change(await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == personId));
        await db.SaveChangesAsync();
    }

    public static async Task ShouldBeStaleAsync(this Task<HttpResponseMessage> request)
    {
        var response = await request;
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, content);
        using var problem = JsonDocument.Parse(content);
        problem.RootElement.GetProperty("code").GetString().ShouldBe("stale_row_version");
    }

    public static async Task ShouldBeAsync(this Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        var response = await request;
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync());
    }
}
