using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Instruments;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>Portfolio-purpose R22 to R27: the asset mix of a portfolio and the asset categories of its lines, on the list and
/// by id.</summary>
[Parallelizable]
public class GetPortfolioAssetMixTests : TestBase
{
    [Test]
    public async Task TheWorkedExample_HasItsMix_AndItsGrowthShareOnceEveryLineIsCategorised()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var aia = await InstrumentAsync(token, "AIA", ("AustralasianEquities", 100));
        var usf = await InstrumentAsync(token, "USF", ("InternationalEquities", 100));
        var nzb = await InstrumentAsync(token, "NZB", ("NewZealandFixedInterest", 100));
        var bal = await InstrumentAsync(token, "BAL");
        var id = await PortfolioAsync(token, (aia, 15m), (usf, 25m), (nzb, 30m), (bal, 30m));

        foreach (var item in await ReadsAsync(token, id))
        {
            Mix(item).ShouldBe([("NewZealandFixedInterest", 30m), ("AustralasianEquities", 15m), ("InternationalEquities", 25m)]);
            item.GetProperty("assetMix").GetProperty("notCategorised").GetDecimal().ShouldBe(30m);
            item.GetProperty("assetMix").GetProperty("growthShare").ValueKind.ShouldBe(JsonValueKind.Null);
            Rows(item.GetProperty("lines")[3]).ShouldBeEmpty();
        }

        var outbox = await OutboxAsync();
        await CategoriseAsync(token, bal,
            ("InternationalEquities", 35), ("AustralasianEquities", 25), ("ListedProperty", 5),
            ("InternationalFixedInterest", 20), ("NewZealandFixedInterest", 10), ("CashAndCashEquivalents", 5));

        foreach (var item in await ReadsAsync(token, id))
        {
            Mix(item).ShouldBe(
            [
                ("CashAndCashEquivalents", 1.5m), ("NewZealandFixedInterest", 33m), ("InternationalFixedInterest", 6m),
                ("AustralasianEquities", 22.5m), ("InternationalEquities", 35.5m), ("ListedProperty", 1.5m)
            ]);
            item.GetProperty("assetMix").GetProperty("notCategorised").GetDecimal().ShouldBe(0m);
            item.GetProperty("assetMix").GetProperty("growthShare").GetDecimal().ShouldBe(59.5m);
            Rows(item.GetProperty("lines")[0]).ShouldBe([("AustralasianEquities", 100)]);
            Rows(item.GetProperty("lines")[3]).ShouldBe(
            [
                ("CashAndCashEquivalents", 5), ("NewZealandFixedInterest", 10), ("InternationalFixedInterest", 20),
                ("AustralasianEquities", 25), ("InternationalEquities", 35), ("ListedProperty", 5)
            ]);
        }

        (await PortfolioHttp.Send(HttpMethod.Put, $"/portfolios/{id}/purpose", token, new
        {
            description = "A mix.",
            objective = (string?)null,
            suitedProfiles = new[] { "Balanced", "Growth" },
            rowVersion = (await ItemAsync(token, id)).GetProperty("rowVersion").GetString()
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Neither write tells another system anything, and a second suited profile repeats no line.
        (await OutboxAsync()).ShouldBe(outbox);
        (await ItemAsync(token, id)).GetProperty("lines").GetArrayLength().ShouldBe(4);
    }

    [Test]
    public async Task ADisabledInstrument_CountsAsAnyOther()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var aia = await InstrumentAsync(token, "AIA", ("AustralasianEquities", 100));
        var nzb = await InstrumentAsync(token, "NZB", ("NewZealandFixedInterest", 100));
        var id = await PortfolioAsync(token, (aia, 40m), (nzb, 60m));
        var rowVersion = (await RiskProfileHttp.GetAsync(token, $"/instruments/{nzb}")).GetProperty("rowVersion").GetString();
        (await InstrumentHttp.Send(HttpMethod.Post, $"/instruments/{nzb}/disable", token, new { rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await ItemAsync(token, id);

        Mix(item).ShouldBe([("NewZealandFixedInterest", 60m), ("AustralasianEquities", 40m)]);
        item.GetProperty("assetMix").GetProperty("growthShare").GetDecimal().ShouldBe(40m);
    }

    [Test]
    public async Task TheAssignmentOfAnAccount_HasNoneOfTheNewFields()
    {
        var world = await AdviserBookWorld.CreateAsync("mix-assignment");
        await world.AssignAsync(world.AdviserA, world.AccountA);

        var assignment = await RiskProfileHttp.GetAsync(world.AdviserA.AccessToken, $"/accounts/{world.AccountA}/portfolio");

        var text = assignment.GetRawText();
        foreach (var field in new[] { "assetMix", "assetCategories", "suitedProfiles", "objective", "description", "purposeStatedAt", "purposeStatedBy" })
        {
            text.ShouldNotContain($"\"{field}\"");
        }
    }

    private static async Task<JsonElement[]> ReadsAsync(string token, Guid id) =>
    [
        await ItemAsync(token, id),
        (await RiskProfileHttp.GetAsync(token, "/portfolios")).GetProperty("items").EnumerateArray().Single()
    ];

    private static Task<JsonElement> ItemAsync(string token, Guid id) => RiskProfileHttp.GetAsync(token, $"/portfolios/{id}");

    private static IEnumerable<(string?, decimal)> Mix(JsonElement item)
    {
        item.TryGetProperty("assetMix", out var mix).ShouldBeTrue("the item has an asset mix");
        return mix.GetProperty("categories").EnumerateArray()
            .Select(row => (row.GetProperty("category").GetString(), row.GetProperty("share").GetDecimal()));
    }

    private static IEnumerable<(string?, int)> Rows(JsonElement line) => line.GetProperty("assetCategories")
        .EnumerateArray().Select(row => (row.GetProperty("category").GetString(), row.GetProperty("percent").GetInt32()));

    private static async Task<int> OutboxAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutboxMessages.IgnoreQueryFilters().CountAsync();
    }

    private static async Task<Guid> InstrumentAsync(string token, string symbol, params (string Category, int Percent)[] rows)
    {
        var id = await CreateAsync(token, "/instruments", new { symbol, name = $"{symbol} name", quoteCurrency = "NZD" });
        if (rows.Length > 0)
        {
            await CategoriseAsync(token, id, rows);
        }

        return id;
    }

    private static async Task CategoriseAsync(string token, Guid id, params (string Category, int Percent)[] rows)
    {
        var rowVersion = (await RiskProfileHttp.GetAsync(token, $"/instruments/{id}")).GetProperty("rowVersion").GetString();
        var response = await InstrumentHttp.Send(HttpMethod.Put, $"/instruments/{id}/asset-categories", token, new
        {
            assetCategories = rows.Select(row => new { category = row.Category, percent = row.Percent }),
            assetCategoryNote = (string?)null,
            rowVersion
        });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static Task<Guid> PortfolioAsync(string token, params (Guid InstrumentId, decimal Weight)[] lines) =>
        CreateAsync(token, "/portfolios", new
        {
            name = "Balanced model",
            baseCurrency = "NZD",
            lines = lines.Select(line => new { instrumentId = line.InstrumentId, targetWeight = line.Weight })
        });

    private static async Task<Guid> CreateAsync(string token, string path, object body)
    {
        var response = await PortfolioHttp.Send(HttpMethod.Post, path, token, body);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }
}
