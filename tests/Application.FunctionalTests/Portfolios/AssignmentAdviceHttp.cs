using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.AdviceRecords.AdviceHttp;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>The advice of an assignment on the routes of docs/features/advice-assignments.md §8.</summary>
internal static class AssignmentAdviceHttp
{
    public const string Note = "The customer chose this portfolio and asked for no advice.";

    public const string RecommendationMessage =
        "RecommendationId must be a recommendation of an advice record in force of the account's customer, for this account or for a new account.";

    /// <summary>R7: another account holds the recommendation for a new account.</summary>
    public const string HeldMessage =
        "Another account of the customer names this recommendation for a new account. On that account, link other advice, say why it follows none, or take the portfolio off.";

    /// <summary>R6: the record of the recommendation for a new account has a recommendation for the account.</summary>
    public const string OwnRecommendationMessage =
        "The advice record has a recommendation for this account. Name that one, not the one for a new account.";

    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    public static string PathOf(Guid accountId) => $"/accounts/{accountId}/portfolio";

    public static Task<HttpResponseMessage> AssignAsync(
        string accessToken, Guid accountId, Guid portfolioId, Guid? recommendationId = null, string? adviceNote = null)
    {
        var body = new JsonObject { ["portfolioId"] = portfolioId };
        if (recommendationId is not null)
        {
            body["recommendationId"] = recommendationId;
        }

        if (adviceNote is not null)
        {
            body["adviceNote"] = adviceNote;
        }

        return Send(HttpMethod.Post, PathOf(accountId), accessToken, body);
    }

    public static Task<HttpResponseMessage> LinkAsync(
        string accessToken, Guid accountId, Guid? recommendationId = null, string? adviceNote = null) =>
        Send(HttpMethod.Post, $"{PathOf(accountId)}/advice", accessToken, new { recommendationId, adviceNote });

    /// <summary>The read of the portfolio of an account.</summary>
    public static async Task<JsonElement> PortfolioOfAsync(string accessToken, Guid accountId) =>
        await ReadAsync(await Send(HttpMethod.Get, PathOf(accountId), accessToken));

    /// <summary>The status of the advice link of the Active assignment.</summary>
    public static async Task<string?> StatusAsync(string accessToken, Guid accountId) =>
        TextOf((await PortfolioOfAsync(accessToken, accountId)).Advice(), "status");

    /// <summary>The <c>advice</c> of a portfolio read or of an item of the history.</summary>
    public static JsonElement Advice(this JsonElement item)
    {
        item.TryGetProperty("advice", out var advice).ShouldBeTrue("The item has no advice.");
        return advice;
    }

    /// <summary>A record of the Customer, in preparation, with one recommendation. Returns the record and the
    /// recommendation.</summary>
    public static async Task<(Guid Record, Guid Recommendation)> PreparedAsync(
        string accessToken,
        Guid customerId,
        string action,
        Guid? accountId,
        Guid? portfolioId,
        Guid? replaces = null,
        string? explainedOn = null)
    {
        var body = Body(Recommendation(action, accountId, portfolioId));
        body["recommendations"]![0]!["whatChanges"] = action is "Change" or "Remove" ? "You hold less in shares." : null;
        body["scope"]!["explainedOn"] = explainedOn ?? Today;
        if (replaces is { } earlier)
        {
            body["replaces"] = earlier;
            body["changeFromEarlier"] = "We looked at it again.";
        }

        var record = await OpenAsync(accessToken, customerId, body);
        var item = await GetAsync(accessToken, customerId, record);
        return (record, RecommendationsOf(item).Single().GetProperty("id").GetGuid());
    }

    /// <summary>The same, given on <paramref name="givenOn"/> (today to start), with the decision of the Customer when
    /// <paramref name="outcome"/> names one.</summary>
    public static async Task<(Guid Record, Guid Recommendation)> GivenAsync(
        string accessToken,
        Guid customerId,
        string action,
        Guid? accountId,
        Guid? portfolioId,
        string? outcome = null,
        Guid? replaces = null,
        string? givenOn = null)
    {
        var made = await PreparedAsync(accessToken, customerId, action, accountId, portfolioId, replaces, givenOn);
        await GiveAsync(accessToken, customerId, made.Record, givenOn ?? Today);
        if (outcome is not null)
        {
            await ActAsync(
                    accessToken, customerId, made.Record, "decisions",
                    DecisionBody(outcome, "The first part.", givenOn ?? Today))
                .ShouldBeAsync(HttpStatusCode.NoContent);
        }

        return made;
    }

    /// <summary>A record of the Customer with <paramref name="recommendations"/>, given today. Returns their ids in that
    /// order.</summary>
    public static async Task<Guid[]> GivenWithAsync(string accessToken, Guid customerId, params JsonObject[] recommendations)
    {
        var body = Body(recommendations);
        body["scope"]!["explainedOn"] = Today;
        var record = await OpenAsync(accessToken, customerId, body);
        var ids = RecommendationsOf(await GetAsync(accessToken, customerId, record))
            .Select(row => row.GetProperty("id").GetGuid())
            .ToArray();
        await GiveAsync(accessToken, customerId, record, Today);
        return ids;
    }

    public static Task WithdrawAsync(string accessToken, Guid customerId, Guid recordId) =>
        ActAsync(accessToken, customerId, recordId, "withdraw", new JsonObject { ["note"] = "Given by mistake." })
            .ShouldBeAsync(HttpStatusCode.NoContent);

    public static Task SetAsync(Tenant tenant, bool needsAdvice, int months = 12) => InDatabaseAsync(async db =>
    {
        var stored = await db.Tenants.SingleAsync(row => row.Id == tenant.Id);
        stored.SetAdvice(AdviceSettings.Create(needsAdvice, months));
        await db.SaveChangesAsync();
    });

    /// <summary>How many assignments, lines and rebalances the platform holds.</summary>
    public static Task<(int Assignments, int Lines, int Rebalances)> RowsAsync() => InDatabaseAsync(async db => (
        await db.AccountPortfolioAssignments.IgnoreQueryFilters().CountAsync(),
        await db.AssignmentAdviceLinks.IgnoreQueryFilters().CountAsync(),
        await db.Rebalances.IgnoreQueryFilters().CountAsync()));
}
