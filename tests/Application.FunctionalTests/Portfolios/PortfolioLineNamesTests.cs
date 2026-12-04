using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Instruments;

namespace MyWealthV2.Application.FunctionalTests.Portfolios;

/// <summary>names-not-ids S2: a portfolio line carries the symbol and the name of its Instrument.</summary>
[Parallelizable]
public class PortfolioLineNamesTests : TestBase
{
    [Test]
    public async Task EveryLine_OfTheGetAndOfTheList_HasTheSymbolAndTheName()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var vti = await CreateInstrumentAsync(token, "VTI", "Vanguard Total Stock Market ETF");
        var fph = await CreateInstrumentAsync(token, "FPH", "Fisher & Paykel Healthcare");
        var id = await CreatePortfolioAsync(token, vti, fph);

        using var item = await ReadAsync(token, $"/portfolios/{id}");
        AssertLines(item.RootElement);

        using var list = await ReadAsync(token, "/portfolios");
        var listed = list.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        AssertLines(listed);
    }

    [Test]
    public async Task ALineOnAnInstrumentDisabledAfterTheSave_StillHasTheSymbolAndTheName()
    {
        var (_, tokens) = await InstrumentHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var vti = await CreateInstrumentAsync(token, "VTI", "Vanguard Total Stock Market ETF");
        var fph = await CreateInstrumentAsync(token, "FPH", "Fisher & Paykel Healthcare");
        var id = await CreatePortfolioAsync(token, vti, fph);

        using (var instrument = await ReadAsync(token, $"/instruments/{fph}"))
        {
            var rowVersion = instrument.RootElement.GetProperty("rowVersion").GetString();
            (await InstrumentHttp.Send(HttpMethod.Post, $"/instruments/{fph}/disable", token, new { rowVersion }))
                .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var item = await ReadAsync(token, $"/portfolios/{id}");
        AssertLines(item.RootElement);
        using var list = await ReadAsync(token, "/portfolios");
        AssertLines(list.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem());
    }

    private static void AssertLines(JsonElement portfolio)
    {
        var lines = portfolio.GetProperty("lines").EnumerateArray().ToList();
        lines.Select(line => line.GetProperty("symbol").GetString()).ShouldBe(["VTI", "FPH"]);
        lines.Select(line => line.GetProperty("name").GetString())
            .ShouldBe(["Vanguard Total Stock Market ETF", "Fisher & Paykel Healthcare"]);
    }

    private static async Task<Guid> CreatePortfolioAsync(string token, Guid first, Guid second)
    {
        var response = await PortfolioHttp.Send(HttpMethod.Post, "/portfolios", token, new
        {
            name = "Balanced Growth",
            baseCurrency = "NZD",
            lines = new[]
            {
                new { instrumentId = first, targetWeight = 60m },
                new { instrumentId = second, targetWeight = 40m }
            }
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateInstrumentAsync(string token, string symbol, string name)
    {
        var response = await InstrumentHttp.Send(HttpMethod.Post, "/instruments", token, new
        {
            symbol,
            name,
            quoteCurrency = "NZD"
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<JsonDocument> ReadAsync(string token, string path)
    {
        var response = await PortfolioHttp.Send(HttpMethod.Get, path, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}
