using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The identity check routes and the rows they write (docs/features/due-diligence-identity-checks.md §8).</summary>
internal static class IdentityCheckHttp
{
    public const string ConsentHow = "Signed application form, section 4.";

    public static string AskPath(Guid customerId, Guid partyId) =>
        $"{DueDiligenceHttp.Path(customerId)}/parties/{partyId}/identity-checks";

    public static string CancelPath(Guid customerId, Guid checkId) =>
        $"{DueDiligenceHttp.Path(customerId)}/identity-checks/{checkId}/cancel";

    /// <summary>§8.1: a check of <paramref name="document"/>, or of none, with a consent of 2026-12-16.</summary>
    public static Dictionary<string, object?> Body(Guid? document) => new()
    {
        ["document"] = document,
        ["consent"] = new Dictionary<string, object?> { ["givenOn"] = "2026-12-16", ["how"] = ConsentHow }
    };

    /// <summary>Posts <paramref name="body"/> (§8.1 with no document when null), with the record's current row version
    /// unless the body has one.</summary>
    public static async Task<HttpResponseMessage> PostAsync(
        string accessToken, Guid customerId, Guid partyId, Dictionary<string, object?>? body = null)
    {
        body ??= Body(null);
        if (!body.ContainsKey("rowVersion"))
        {
            body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(accessToken, customerId));
        }

        return await DueDiligenceHttp.Send(HttpMethod.Post, AskPath(customerId, partyId), accessToken, body);
    }

    public static async Task<Guid> AskAsync(string accessToken, Guid customerId, Guid partyId, Guid? document = null) =>
        await EvidenceHttp.CreatedIdAsync(await PostAsync(accessToken, customerId, partyId, Body(document)));

    public static Task<HttpResponseMessage> CancelAsync(string accessToken, Guid customerId, Guid checkId) =>
        DueDiligenceHttp.Send(HttpMethod.Post, CancelPath(customerId, checkId), accessToken, new Dictionary<string, object?>());

    /// <summary>Names <paramref name="connection"/> as the identity check connection of the Tenant.</summary>
    public static async Task SetTenantAsync(int tenantId, string? connection = FakeIdentityCheckConnections.Simulator)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(row => row.Id == tenantId);
        tenant.SetIdentityCheckConnection(connection);
        await db.SaveChangesAsync();
    }

    /// <summary>The checks of the Customer's record as stored, with their results, oldest first.</summary>
    public static async Task<List<DueDiligenceIdentityCheck>> StoredChecksAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var recordIds = db.DueDiligenceRecords.IgnoreQueryFilters()
            .Where(record => db.DomainUsers.IgnoreQueryFilters().Any(user => user.Id == record.CustomerId && user.PublicId == customerId))
            .Select(record => record.Id);
        return await db.DueDiligenceIdentityChecks.IgnoreQueryFilters().AsNoTracking()
            .Include(check => check.Results)
            .Where(check => recordIds.Contains(check.RecordId))
            .OrderBy(check => check.RequestedAt).ThenBy(check => check.Id)
            .ToListAsync();
    }

    /// <summary>Writes a check of the party straight through the Domain types, as the rich seed does: asked by the
    /// party's record's Adviser-free caller <paramref name="byUserId"/>, and answered with <paramref name="results"/>
    /// when they are given.</summary>
    public static async Task<Guid> AddStoredCheckAsync(
        Guid customerId,
        Guid partyId,
        int byUserId,
        IReadOnlyList<IdentityCheckFinding>? results = null,
        int? documentId = null,
        bool cancelled = false)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var record = await db.DueDiligenceRecords.IgnoreQueryFilters()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .SingleAsync(row => db.DomainUsers.IgnoreQueryFilters().Any(user => user.Id == row.CustomerId && user.PublicId == customerId));
        var party = record.Parties.Single(row => row.PublicId == partyId);
        var submission = record.CurrentSubmission;
        var at = DateTimeOffset.UtcNow;
        var check = DueDiligenceIdentityCheck.Ask(
            record.TenantId,
            record.Id,
            party.Id,
            submission.Id,
            submission.ParticularsOf(party),
            documentId,
            new IdentityCheckConsent(new DateOnly(2026, 12, 16), ConsentHow),
            FakeIdentityCheckConnections.Simulator,
            "NZ",
            new DueDiligenceActor(byUserId, "Seeded Person"),
            at);
        if (results is not null)
        {
            check.Answer($"IC{Guid.NewGuid():N}"[..20], results, at);
        }
        else if (cancelled)
        {
            check.Cancel(new DueDiligenceActor(byUserId, "Seeded Person"), at);
        }

        check.CreatedBy = "test";
        db.DueDiligenceIdentityChecks.Add(check);
        await db.SaveChangesAsync();
        return check.PublicId;
    }

    /// <summary>The internal id of a document.</summary>
    public static async Task<int> DocumentIdAsync(Guid documentId) => (await EvidenceHttp.StoredDocumentAsync(documentId)).Id;

    /// <summary>The party entry of the evidence read for <paramref name="partyId"/>.</summary>
    public static JsonElement Party(JsonElement evidence, Guid partyId) =>
        evidence.GetProperty("parties").EnumerateArray().Single(party => party.GetProperty("id").GetGuid() == partyId);

    /// <summary>The check items of the party <paramref name="partyId"/> on the evidence read.</summary>
    public static JsonElement[] Checks(JsonElement evidence, Guid partyId) =>
        Party(evidence, partyId).GetProperty("identityChecks").EnumerateArray().ToArray();
}
