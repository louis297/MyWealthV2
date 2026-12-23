using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>The routes of docs/features/advice-review.md §8.</summary>
internal static class AdviceReviewHttp
{
    public const string Firm = "/advice-review-reasons";

    public const string NoteMessage = "Note is required and must be at most 1000 characters.";

    public const string Note = "The customer said that they will stop work next year.";

    /// <summary>Every kind name in the order of §4.3.</summary>
    public static readonly string[] AllKinds = Enum.GetNames<AdviceReviewReasonKind>();

    public static readonly string[] ItemNames =
        ["id", "kind", "status", "raisedAt", "raisedBy", "note", "adviceRecord", "account", "detail", "closed"];

    public static string Path(Guid customerId) => $"/users/customers/{customerId}/advice-review";

    public static string ReasonsPath(Guid customerId) => $"{Path(customerId)}/reasons";

    public static string CheckPath(Guid customerId) => $"{Path(customerId)}/check";

    public static string DecisionsPath(Guid customerId) => $"{Path(customerId)}/decisions";

    public static Task<JsonElement> ReviewAsync(string accessToken, Guid customerId) => GetAsync(accessToken, Path(customerId));

    public static async Task<JsonElement> GetAsync(string accessToken, string path) =>
        await AdviceHttp.ReadAsync(await AdviceHttp.Send(HttpMethod.Get, path, accessToken));

    /// <summary>Raises a reason by hand and returns its id.</summary>
    public static async Task<Guid> RaiseAsync(string accessToken, Guid customerId, string note = Note) =>
        await CreatedAsync(await AdviceHttp.Send(HttpMethod.Post, ReasonsPath(customerId), accessToken, new { note }));

    public static async Task<Guid> CreatedAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(["id"]);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>The items of <c>GET …/advice-review/reasons</c>, the newest first.</summary>
    public static Task<JsonElement[]> ReasonsAsync(string accessToken, Guid customerId, string? query = null) =>
        AdviceHttp.LinesAsync(accessToken, ReasonsPath(customerId) + (query is null ? "" : "?" + query));

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static Guid[] IdsOf(IEnumerable<JsonElement> items) => items.Select(IdOf).ToArray();

    /// <summary>The reasons of the Customer as stored, the oldest first.</summary>
    public static Task<List<AdviceReviewReason>> StoredAsync(Guid customerId) => AdviceHttp.InDatabaseAsync(async db =>
    {
        var customer = await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == customerId);
        return await db.AdviceReviewReasons.IgnoreQueryFilters().AsNoTracking()
            .Where(reason => reason.CustomerId == customer.Id)
            .OrderBy(reason => reason.Id)
            .ToListAsync();
    });

    public static Task<int> RowsAsync() =>
        AdviceHttp.InDatabaseAsync(db => db.AdviceReviewReasons.IgnoreQueryFilters().CountAsync());
}
