using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>The routes of the review of a due diligence record (docs/features/due-diligence-review.md §8).</summary>
internal static class ReviewHttp
{
    public const string NoteMessage = "Note is required and must be at most 1000 characters.";

    public const string NotApprovedMessage = "The customer has no approved due diligence record.";

    public static string Path(Guid customerId) => $"{DueDiligenceHttp.Path(customerId)}/review";

    public static string ReasonsPath(Guid customerId) => $"{Path(customerId)}/reasons";

    public static string CheckPath(Guid customerId) => $"{Path(customerId)}/check";

    public static string NoUpdatePath(Guid customerId) => $"{Path(customerId)}/no-update";

    public static string DecisionsPath(Guid customerId) => $"{Path(customerId)}/decisions";

    public static Task<HttpResponseMessage> RaiseResponseAsync(string accessToken, Guid customerId, string? note) =>
        DueDiligenceHttp.Send(HttpMethod.Post, ReasonsPath(customerId), accessToken, new { note });

    /// <summary>Raises a reason by hand and returns its id.</summary>
    public static async Task<Guid> RaiseAsync(string accessToken, Guid customerId, string note = "The customer sold their business.")
    {
        var response = await RaiseResponseAsync(accessToken, customerId, note);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Has the record checked now.</summary>
    public static async Task CheckAsync(string accessToken, Guid customerId) =>
        await DecisionHttp.ShouldBeNoContent(
            await DueDiligenceHttp.Send(HttpMethod.Post, CheckPath(customerId), accessToken, new { }));

    public static async Task<JsonElement> GetJsonAsync(string accessToken, string path)
    {
        var response = await DueDiligenceHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    /// <summary>The items of <c>GET …/review/reasons</c>.</summary>
    public static async Task<JsonElement[]> ReasonsAsync(string accessToken, Guid customerId, string? query = null) =>
        (await GetJsonAsync(accessToken, ReasonsPath(customerId) + (query is null ? "" : "?" + query)))
        .GetProperty("items").EnumerateArray().ToArray();

    /// <summary>The kinds of <see cref="ReasonsAsync"/>.</summary>
    public static async Task<string[]> KindsAsync(string accessToken, Guid customerId, string? query = null) =>
        (await ReasonsAsync(accessToken, customerId, query)).Select(item => item.GetProperty("kind").GetString()!).ToArray();

    /// <summary>The reasons of the record of <paramref name="customerId"/> as stored, oldest first.</summary>
    public static async Task<List<DueDiligenceReviewReason>> StoredAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(user => user.PublicId == customerId);
        var recordId = await db.DueDiligenceRecords.IgnoreQueryFilters()
            .Where(record => record.CustomerId == customer.Id).Select(record => record.Id).SingleOrDefaultAsync();
        return await db.DueDiligenceReviewReasons.IgnoreQueryFilters().AsNoTracking()
            .Where(reason => reason.RecordId == recordId)
            .OrderBy(reason => reason.Id)
            .ToListAsync();
    }

    /// <summary>Writes a reason the check would write, straight in the database, against the approved submission of
    /// <paramref name="customerId"/>: <paramref name="raise"/> is given the tenant, the record, the approved submission and
    /// its number.</summary>
    public static async Task<Guid> AddAsync(
        Guid customerId,
        Func<int, int, int, int, DueDiligenceReviewReason> raise)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(user => user.PublicId == customerId);
        var record = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Submissions)
            .SingleAsync(row => row.CustomerId == customer.Id);
        var approved = record.ApprovedSubmission!;
        var reason = raise(record.TenantId, record.Id, approved.Id, approved.Number);
        reason.CreatedBy = "test";
        db.DueDiligenceReviewReasons.Add(reason);
        await db.SaveChangesAsync();
        return reason.PublicId;
    }

    /// <summary>Disables the Customer straight in the database.</summary>
    public static async Task DisableAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == customerId);
        customer.Disable();
        await db.SaveChangesAsync();
    }

    /// <summary>The time of now, so that a reason the check writes sorts after one written before.</summary>
    public static DateTimeOffset Now => DateTimeOffset.UtcNow;

    /// <summary>A reason the check would write for a rating that left the list.</summary>
    public static Func<int, int, int, int, DueDiligenceReviewReason> RatingNotOnList(string name = "Elevated") =>
        (tenant, record, submission, number) =>
            DueDiligenceReviewReason.RaiseRiskRatingNotOnList(tenant, record, submission, number, name, Now);

    /// <summary>Every kind name in the order of §4.3.</summary>
    public static readonly string[] AllKinds = Enum.GetNames<ReviewReasonKind>();
}

/// <summary>What the tests of the review check set and read straight in the database.</summary>
internal static class ReviewDb
{
    /// <summary>Sets <c>ReviewMonths</c> of the rating <paramref name="name"/> of the Tenant.</summary>
    public static async Task SetRatingMonthsAsync(int tenantId, string name, int? months)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [TenantRiskRatings] SET [ReviewMonths] = {months} WHERE [TenantId] = {tenantId} AND [Name] = {name}");
    }

    /// <summary>Sets the review settings of the Tenant.</summary>
    public static async Task SetReviewAsync(int tenantId, Domain.DueDiligence.ReviewSettings settings)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(row => row.Id == tenantId);
        tenant.SetReview(settings);
        await db.SaveChangesAsync();
    }

    /// <summary>The time the approved submission of <paramref name="customerId"/> was approved.</summary>
    public static async Task<DateTimeOffset> ApprovedAtAsync(Guid customerId) =>
        (await DecisionHttp.StoredRecordAsync(customerId))!.ApprovedSubmission!.DecidedAt!.Value;

    /// <summary>Runs the review check of the record of <paramref name="customerId"/> at <paramref name="now"/>, as the job
    /// and the check on demand run it.</summary>
    public static async Task<IReadOnlyList<DueDiligenceReviewReason>> CheckAtAsync(Guid customerId, DateTimeOffset now)
    {
        var recordId = (await DecisionHttp.StoredRecordAsync(customerId))!.Id;
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Application.DueDiligence.ReviewChecks>()
            .CheckAsync(recordId, now);
    }

    /// <summary>The time of the last check of the record of <paramref name="customerId"/>, or null.</summary>
    public static async Task<DateTimeOffset?> CheckedAtAsync(Guid customerId)
    {
        var recordId = (await DecisionHttp.StoredRecordAsync(customerId))?.Id;
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceReviewChecks.IgnoreQueryFilters()
            .Where(check => check.RecordId == recordId)
            .Select(check => (DateTimeOffset?)check.CheckedAt)
            .SingleOrDefaultAsync();
    }

    /// <summary>Closes the reason <paramref name="reasonId"/> as an approval of the approved submission would.</summary>
    public static async Task CloseAsync(Guid reasonId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reason = await db.DueDiligenceReviewReasons.IgnoreQueryFilters().SingleAsync(row => row.PublicId == reasonId);
        var by = await db.DomainUsers.IgnoreQueryFilters()
            .FirstAsync(user => user.TenantId == reason.TenantId && user.Role == UserRole.TenantAdmin);
        reason.CloseByApproval(reason.SubmissionId, new Domain.DueDiligence.DueDiligenceActor(by.Id, by.Name), DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
    }
}
