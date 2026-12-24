using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AdviceRecords;

/// <summary>The routes of docs/features/advice-records.md §8, with the texts of its §1.1.</summary>
internal static class AdviceHttp
{
    public const string Title = "Investing your savings for retirement";
    public const string StaleRowVersion = "AAAAAAAAAAE=";

    public static string Path(Guid customerId) => $"/users/customers/{customerId}/advice-records";

    public static string Path(Guid customerId, Guid recordId) => $"{Path(customerId)}/{recordId}";

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static async Task<JsonElement> GetAsync(string accessToken, Guid customerId, Guid recordId) =>
        await ReadAsync(await Send(HttpMethod.Get, Path(customerId, recordId), accessToken));

    /// <summary>The lines of a list, with its envelope checked.</summary>
    public static async Task<JsonElement[]> LinesAsync(string accessToken, string path)
    {
        var list = await ReadAsync(await Send(HttpMethod.Get, path, accessToken));
        Names(list).ShouldBe(["items", "page", "pageSize", "totalCount"]);
        return list.GetProperty("items").EnumerateArray().ToArray();
    }

    /// <summary>Opens a record and returns its id.</summary>
    public static async Task<Guid> OpenAsync(string accessToken, Guid customerId, JsonObject body)
    {
        var response = await Send(HttpMethod.Post, Path(customerId), accessToken, body);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Saves <paramref name="body"/> with the row version of the moment and returns the item after it.</summary>
    public static async Task<JsonElement> SaveAsync(string accessToken, Guid customerId, Guid recordId, JsonObject body)
    {
        body["rowVersion"] = RowVersionOf(await GetAsync(accessToken, customerId, recordId));
        var response = await Send(HttpMethod.Put, Path(customerId, recordId), accessToken, body);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        return await GetAsync(accessToken, customerId, recordId);
    }

    /// <summary>One of the actions on a record: <c>discard</c>, <c>give</c>, <c>decisions</c>, <c>withdraw</c>.</summary>
    public static async Task<HttpResponseMessage> ActAsync(
        string accessToken, Guid customerId, Guid recordId, string action, JsonObject? body = null)
    {
        body ??= [];
        if (!body.ContainsKey("rowVersion"))
        {
            body["rowVersion"] = RowVersionOf(await GetAsync(accessToken, customerId, recordId));
        }

        return await Send(HttpMethod.Post, $"{Path(customerId, recordId)}/{action}", accessToken, body);
    }

    /// <summary>Gives the record and returns the item after it.</summary>
    public static async Task<JsonElement> GiveAsync(
        string accessToken, Guid customerId, Guid recordId, string givenOn = "2026-12-22", string channel = "Email",
        Guid? adviserId = null)
    {
        await ActAsync(accessToken, customerId, recordId, "give", GiveBody(givenOn, channel, adviserId))
            .ShouldBeAsync(HttpStatusCode.NoContent);
        var item = await GetAsync(accessToken, customerId, recordId);
        TextOf(item, "status").ShouldBe("Given");
        return item;
    }

    /// <summary>The body of a give. It has no <c>adviserId</c> when none is named, as a caller that knows of none sends it.</summary>
    public static JsonObject GiveBody(string? givenOn = "2026-12-22", string? channel = "Email", Guid? adviserId = null)
    {
        var body = new JsonObject { ["givenOn"] = givenOn, ["channel"] = channel };
        if (adviserId is not null)
        {
            body["adviserId"] = adviserId;
        }

        return body;
    }

    public static JsonObject DecisionBody(string? outcome = "Accepted", string? note = null, string? decidedOn = "2026-12-22") => new()
    {
        ["outcome"] = outcome,
        ["decidedOn"] = decidedOn,
        ["channel"] = "Phone",
        ["understanding"] = "The customer described the fall of a third in their own words.",
        ["note"] = note
    };

    public static string RowVersionOf(JsonElement item) => item.GetProperty("rowVersion").GetString()!;

    public static JsonObject TitleOnly(string title = Title) => new() { ["title"] = title };

    /// <summary>The record of §1.1 with every text, and <paramref name="recommendations"/>.</summary>
    public static JsonObject Body(params JsonObject[] recommendations) => new()
    {
        ["title"] = Title,
        ["scope"] = new JsonObject
        {
            ["text"] = "An investment plan for the savings you hold at the bank.",
            ["limits"] = "We give no advice on the mortgage.",
            ["explainedOn"] = "2026-12-21"
        },
        ["recommendations"] = new JsonArray([.. recommendations]),
        ["otherAdvice"] = "Keep three months of spending at the bank.",
        ["conduct"] = new JsonObject { ["conflicts"] = "Our firm earns its advisory fee.", ["extraCare"] = "We met twice." }
    };

    public static JsonObject Recommendation(
        string? action, Guid? accountId = null, Guid? portfolioId = null, Guid? id = null, params Guid[] goalIds)
    {
        var body = new JsonObject
        {
            ["accountId"] = accountId,
            ["action"] = action,
            ["portfolioId"] = portfolioId,
            ["goalIds"] = new JsonArray(goalIds.Select(goal => (JsonNode)goal).ToArray()),
            ["reasons"] = "You will not need this money for 25 years.",
            ["risks"] = "The value can fall by a third or more in a bad year."
        };
        if (id is { } stored)
        {
            body["id"] = stored;
        }

        return body;
    }

    /// <summary>R23: the recommendation with the reason for a portfolio that does not name the Customer's risk profile.</summary>
    public static JsonObject Departure(JsonObject recommendation, string reason = "The money is needed in four years.")
    {
        recommendation["departureReason"] = reason;
        return recommendation;
    }

    public static JsonElement[] RecommendationsOf(JsonElement item) => item.GetProperty("recommendations").EnumerateArray().ToArray();

    public static string? TextOf(JsonElement item, string field) => item.GetProperty(field).GetString();

    /// <summary>R21: the names of what a record or a recommendation still needs.</summary>
    public static string[] Missing(JsonElement item) =>
        item.GetProperty("missing").EnumerateArray().Select(entry => entry.GetString()!).ToArray();

    /// <summary>States which risk profiles the portfolio suits.</summary>
    public static async Task StatePurposeAsync(string accessToken, Guid portfolioId, params string[] suitedProfiles)
    {
        var item = await ReadAsync(await Send(HttpMethod.Get, $"/portfolios/{portfolioId}", accessToken));
        var response = await Send(HttpMethod.Put, $"/portfolios/{portfolioId}/purpose", accessToken, new
        {
            description = "A mix of shares and bonds.",
            objective = "Growth over ten years or more.",
            suitedProfiles,
            rowVersion = RowVersionOf(item)
        });
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
    }

    public static string[] Names(JsonElement item) => item.EnumerateObject().Select(property => property.Name).ToArray();

    public static async Task ShouldBeRefusedAsync(HttpResponseMessage response, string key, string message)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        var errors = json.RootElement.GetProperty("errors");
        errors.EnumerateObject().Select(property => property.Name).ShouldBe([key], message);
        errors.GetProperty(key).EnumerateArray().Select(entry => entry.GetString()).ShouldBe([message]);
    }

    public static async Task ShouldBeAsync(this Task<HttpResponseMessage> request, HttpStatusCode status, string? why = null)
    {
        var response = await request;
        response.StatusCode.ShouldBe(status, why ?? await response.Content.ReadAsStringAsync());
    }

    public static async Task<Guid> AccountAsync(NominatedWorld world, User? customer = null, string name = "Long-term savings") =>
        await AccountHttp.OpenAccountAsync(
            world.TenantAdmin.AccessToken, (customer ?? world.Customer).PublicId, name, "Brokerage", "NZD", "Custodial");

    /// <summary>A portfolio of one instrument of its own, created through the API.</summary>
    public static async Task<Guid> PortfolioAsync(string accessToken, string name)
    {
        var instrument = await CustodialHttp.CreateInstrumentAsync(
            accessToken, "ADV" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant(), "NZD", 10m);
        return await CustodialHttp.ReadIdAsync(await Send(HttpMethod.Post, "/portfolios", accessToken, new
        {
            name,
            baseCurrency = "NZD",
            cashResidualPercent = 0m,
            minimumTrade = 1m,
            lines = new[] { new { instrumentId = instrument, targetWeight = 100m } }
        }));
    }

    /// <summary>Makes the account follow the portfolio, straight in the database: no rebalance and no order.</summary>
    public static Task FollowAsync(Guid accountId, Guid portfolioId) => InDatabaseAsync(async db =>
    {
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var portfolio = await db.Portfolios.IgnoreQueryFilters().SingleAsync(row => row.PublicId == portfolioId);
        var current = await db.AccountPortfolioAssignments.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.AccountId == account.Id && row.Status == Domain.Enums.AssignmentStatus.Active);
        var now = DateTimeOffset.UtcNow;
        var assignment = AccountPortfolioAssignment.Assign(current, account.TenantId, account.Id, portfolio.Id, "test", now);
        assignment.Created = now;
        assignment.CreatedBy = "test";
        assignment.ClearDomainEvents();
        current?.ClearDomainEvents();
        if (current is not null)
        {
            await db.SaveChangesAsync();
        }

        db.AccountPortfolioAssignments.Add(assignment);
        await db.SaveChangesAsync();
    });

    public static async Task InDatabaseAsync(Func<ApplicationDbContext, Task> action)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public static async Task<T> InDatabaseAsync<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public static Task<int> RecordsAsync() => InDatabaseAsync(db => db.AdviceRecords.IgnoreQueryFilters().CountAsync());
}
