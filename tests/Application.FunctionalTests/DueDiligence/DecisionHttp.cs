using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The actions and reads of the decision on a due diligence record (docs/features/due-diligence-decision.md §8).</summary>
internal static class DecisionHttp
{
    public const string RatingReason = "New Zealand resident, salary earner, deposits as expected for a retirement plan.";

    public static string ActionPath(Guid customerId, string action) => $"{DueDiligenceHttp.Path(customerId)}/{action}";

    public static string SubmissionsPath(Guid customerId) => $"{DueDiligenceHttp.Path(customerId)}/submissions";

    /// <summary>Posts <paramref name="body"/> to the action, with the record's current row version unless the body
    /// has one. Before an approval it screens the parties (due-diligence-screening §9.1).</summary>
    public static async Task<HttpResponseMessage> PostAsync(
        string accessToken, Guid customerId, string action, Dictionary<string, object?>? body = null)
    {
        body ??= [];
        if (!body.ContainsKey("rowVersion"))
        {
            body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(accessToken, customerId));
        }

        // Due-diligence-screening §9.1: the shared helper screens the parties before an approval, so that a test of
        // another rule is held by nothing of the screening.
        if (action == "approve")
        {
            await DueDiligenceFixture.ScreenAsync(customerId);
        }

        var path = action == "start" ? SubmissionsPath(customerId) : ActionPath(customerId, action);
        return await DueDiligenceHttp.Send(HttpMethod.Post, path, accessToken, body);
    }

    public static async Task SubmitAsync(string accessToken, Guid customerId) =>
        await ShouldBeNoContent(await PostAsync(accessToken, customerId, "submit"));

    public static async Task ReturnAsync(string accessToken, Guid customerId, string note = "Please check the address.") =>
        await ShouldBeNoContent(await PostAsync(accessToken, customerId, "return", new() { ["note"] = note }));

    public static Dictionary<string, object?> ApproveBody(string rating = "Low", string? note = null) => new()
    {
        ["level"] = "Standard",
        ["riskRating"] = rating,
        ["riskRatingReason"] = RatingReason,
        ["note"] = note
    };

    public static async Task ApproveAsync(string accessToken, Guid customerId, string rating = "Low", string? note = null) =>
        await ShouldBeNoContent(await PostAsync(accessToken, customerId, "approve", ApproveBody(rating, note)));

    public static async Task DeclineAsync(string accessToken, Guid customerId, string note = "The source of funds is not shown.") =>
        await ShouldBeNoContent(await PostAsync(accessToken, customerId, "decline", new() { ["note"] = note }));

    public static async Task<int> StartAsync(string accessToken, Guid customerId)
    {
        var response = await PostAsync(accessToken, customerId, "start");
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("number").GetInt32();
    }

    public static async Task DiscardAsync(string accessToken, Guid customerId) =>
        await ShouldBeNoContent(await PostAsync(accessToken, customerId, "discard"));

    /// <summary>The world of withdrawals §10 with a whole record for Ned and a verification of the name and the date of
    /// birth by Ann from a passport: the record is ready.</summary>
    public static async Task<(NominatedWorld World, Guid PartyId, Guid VerificationId)> ReadyWorldAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync(name, code);
        var token = world.AdviserToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var verification = await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, EvidenceHttp.InPerson(passport));
        return (world, party, verification);
    }

    /// <summary><see cref="ReadyWorldAsync"/>, submitted by Ann and approved by Tess.</summary>
    public static async Task<(NominatedWorld World, Guid PartyId, Guid VerificationId)> ApprovedWorldAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var ready = await ReadyWorldAsync(name, code);
        await SubmitAsync(ready.World.AdviserToken.AccessToken, ready.World.Customer.PublicId);
        await ApproveAsync(ready.World.TenantAdmin.AccessToken, ready.World.Customer.PublicId);
        return ready;
    }

    /// <summary>The record of a Customer as stored, with its submissions and what they rest on.</summary>
    public static async Task<DueDiligenceRecord?> StoredRecordAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(user => user.PublicId == customerId);
        return await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Include(record => record.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(record => record.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .Include(record => record.Submissions).ThenInclude(submission => submission.RestsOn)
            .SingleOrDefaultAsync(record => record.CustomerId == customer.Id);
    }

    /// <summary>The internal id of a verification.</summary>
    public static async Task<int> VerificationIdAsync(Guid verificationId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.IdentityVerifications.IgnoreQueryFilters().Where(row => row.PublicId == verificationId)
            .Select(row => row.Id).SingleAsync();
    }

    /// <summary>The messages of <c>errors.{field}</c> of a 400.</summary>
    public static async Task<string[]> ErrorsAtAsync(HttpResponseMessage response, string field)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.TryGetProperty("errors", out var errors).ShouldBeTrue(content);
        errors.TryGetProperty(field, out var messages).ShouldBeTrue(content);
        return messages.EnumerateArray().Select(message => message.GetString()!).ToArray();
    }

    public static async Task ShouldBeNoContent(HttpResponseMessage response) =>
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
}
