using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The screening routes (docs/features/due-diligence-screening.md §8), and screenings written straight in the
/// database through the Domain types.</summary>
internal static class ScreeningHttp
{
    public const string Searched = "Web search of the full name with \"minister\", \"sanctions\" and \"court\".";

    /// <summary>The current UTC day, as <c>yyyy-MM-dd</c>: a day an own search may name.</summary>
    public static string Today => DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    public static string ScreeningPath(Guid customerId) => $"{DueDiligenceHttp.Path(customerId)}/screening";

    public static string ScreeningsPath(Guid customerId) => $"{DueDiligenceHttp.Path(customerId)}/screenings";

    public static string OwnSearchPath(Guid customerId, Guid partyId) =>
        $"{DueDiligenceHttp.Path(customerId)}/parties/{partyId}/screenings";

    public static string RequestPath(Guid customerId, Guid partyId) => $"{OwnSearchPath(customerId, partyId)}/request";

    public static string HitPath(Guid customerId, Guid hitId, string action) =>
        $"{DueDiligenceHttp.Path(customerId)}/hits/{hitId}/{action}";

    public static Dictionary<string, object?> Entry(
        string kind = "PoliticallyExposedPerson",
        string name = "Sam Rivers",
        string listName = "Sample list of prominent public functions",
        string detail = "Sample entry: a former deputy minister.") => new()
    {
        ["kind"] = kind,
        ["name"] = name,
        ["listName"] = listName,
        ["detail"] = detail
    };

    /// <summary>An own search with <paramref name="hits"/> (none by default), with the record's current row version
    /// unless <paramref name="rowVersion"/> says.</summary>
    public static async Task<HttpResponseMessage> PostOwnSearchAsync(
        string accessToken,
        Guid customerId,
        Guid partyId,
        IEnumerable<Dictionary<string, object?>>? hits = null,
        string? rowVersion = null)
    {
        rowVersion ??= DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(accessToken, customerId));
        return await DueDiligenceHttp.Send(HttpMethod.Post, OwnSearchPath(customerId, partyId), accessToken, new Dictionary<string, object?>
        {
            ["searched"] = Searched,
            ["searchedOn"] = Today,
            ["hits"] = (hits ?? []).ToList(),
            ["rowVersion"] = rowVersion
        });
    }

    public static async Task<Guid> OwnSearchAsync(
        string accessToken,
        Guid customerId,
        Guid partyId,
        IEnumerable<Dictionary<string, object?>>? hits = null) =>
        await EvidenceHttp.CreatedIdAsync(await PostOwnSearchAsync(accessToken, customerId, partyId, hits));

    public static async Task<JsonElement> GetScreeningAsync(string accessToken, Guid customerId) =>
        await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, ScreeningPath(customerId), accessToken));

    public static async Task<JsonElement> GetScreeningsAsync(string accessToken, Guid customerId) =>
        await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, ScreeningsPath(customerId), accessToken));

    /// <summary>The one party of the screening read.</summary>
    public static JsonElement Party(JsonElement read) => read.GetProperty("parties").EnumerateArray().Single();

    /// <summary>The hits of the one party of the screening read.</summary>
    public static JsonElement[] Hits(JsonElement read) => Party(read).GetProperty("hits").EnumerateArray().ToArray();

    /// <summary>Gives the Tenant <paramref name="tenantId"/> its screening settings.</summary>
    public static async Task SetTenantAsync(
        int tenantId,
        string? connection = FakeScreeningConnections.Simulator,
        bool approvalWaits = true,
        int? repeatDays = 30)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(row => row.Id == tenantId);
        tenant.SetScreening(ScreeningSettings.Create(connection, approvalWaits, repeatDays));
        await db.SaveChangesAsync();
    }

    /// <summary>Writes a provider screening of the Customer party of <paramref name="customerPublicId"/>, of the
    /// particulars of the current submission, straight in the database; returns its PublicId.</summary>
    public static async Task<Guid> AddPendingAsync(
        Guid customerPublicId,
        ScreeningTrigger trigger = ScreeningTrigger.Submission,
        string connection = FakeScreeningConnections.Simulator,
        DateTimeOffset? at = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var record = await StoredRecordAsync(db, customerPublicId);
        var party = record.CustomerParty;
        var by = trigger == ScreeningTrigger.Request
            ? await db.DomainUsers.IgnoreQueryFilters()
                .Where(user => user.TenantId == record.TenantId && user.Role == UserRole.TenantAdmin)
                .Select(user => new DueDiligenceActor(user.Id, user.Name))
                .FirstAsync()
            : null;
        var screening = DueDiligenceScreening.Request(
            record.TenantId,
            record.Id,
            party.Id,
            record.CurrentSubmission.Id,
            record.CurrentSubmission.ParticularsOf(party),
            trigger,
            connection,
            by,
            at ?? DateTimeOffset.UtcNow);
        screening.CreatedBy = "test";
        db.DueDiligenceScreenings.Add(screening);
        await db.SaveChangesAsync();
        return screening.PublicId;
    }

    /// <summary>Writes a provider screening of the Customer party of <paramref name="customerPublicId"/>, asked for at
    /// <paramref name="requestedAt"/> and answered with no hit, straight in the database.</summary>
    public static async Task AddAnsweredAsync(Guid customerPublicId, DateTimeOffset requestedAt)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var record = await StoredRecordAsync(db, customerPublicId);
        var party = record.CustomerParty;
        var screening = DueDiligenceScreening.Request(
            record.TenantId, record.Id, party.Id, record.CurrentSubmission.Id, record.CurrentSubmission.ParticularsOf(party),
            ScreeningTrigger.Repeat, FakeScreeningConnections.Simulator, null, requestedAt);
        screening.Answer("fake-SC0", false, requestedAt);
        screening.CreatedBy = "test";
        db.DueDiligenceScreenings.Add(screening);
        await db.SaveChangesAsync();
    }

    /// <summary>Runs the send step of the functional host's connection.</summary>
    public static async Task SendAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MyWealthV2.Application.DueDiligence.SendScreenings>()
            .RunAsync(FakeScreeningConnections.Simulator);
    }

    /// <summary>The screenings of the record of <paramref name="customerPublicId"/>, as stored.</summary>
    public static async Task<List<DueDiligenceScreening>> StoredScreeningsAsync(Guid customerPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(user => user.PublicId == customerPublicId);
        var records = db.DueDiligenceRecords.IgnoreQueryFilters().Where(record => record.CustomerId == customer.Id)
            .Select(record => record.Id);
        return await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking()
            .Where(screening => records.Contains(screening.RecordId))
            .OrderBy(screening => screening.Id)
            .ToListAsync();
    }

    /// <summary>The hits of the record of <paramref name="customerPublicId"/>, as stored, with results and actions.</summary>
    public static async Task<List<ScreeningHit>> StoredHitsAsync(Guid customerPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(user => user.PublicId == customerPublicId);
        var records = db.DueDiligenceRecords.IgnoreQueryFilters().Where(record => record.CustomerId == customer.Id)
            .Select(record => record.Id);
        return await db.ScreeningHits.IgnoreQueryFilters().AsNoTracking()
            .Include(hit => hit.Results)
            .Include(hit => hit.Actions)
            .Where(hit => records.Contains(hit.RecordId))
            .OrderBy(hit => hit.Id)
            .ToListAsync();
    }

    /// <summary>Asserts a 201 and nothing else.</summary>
    public static async Task ShouldBeCreated(HttpResponseMessage response) =>
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());

    private static async Task<DueDiligenceRecord> StoredRecordAsync(ApplicationDbContext db, Guid customerPublicId)
    {
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(user => user.PublicId == customerPublicId);
        return await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Include(record => record.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(record => record.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .SingleAsync(record => record.CustomerId == customer.Id);
    }
}
