using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.FactFinds.FactFindHttp;

namespace MyWealthV2.Application.FunctionalTests.FactFinds;

/// <summary>Fact-finds R10, R22: the net worth read beside the fact find, on both reads. What the Customer holds on the platform
/// and what the lines say stay apart.</summary>
[Parallelizable]
public class FactFindNetWorthTests : TestBase
{
    [Test]
    public async Task BothReads_CarryTheFieldsOfTheNetWorthRead_AndALineChangesNone_AndAnAccountNoTotal()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = world.Customer.PublicId;
        var custodial = await CustodialHttp.OpenCustodialAsync(token, id);
        var external = await CustodialHttp.OpenExternalAsync(token, id);
        (await CustodialHttp.FundAsync(token, custodial, 1500m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CustodialHttp.FundAsync(token, external, 250m, external: true)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var expected = await NetWorthAsync(token, id);
        expected["byCustodyMode"]!.AsArray().Count.ShouldBe(2);

        ShouldMatch(await GetAsync(token, id), expected);
        ShouldMatch(await GetAsync(world.AdviserToken.AccessToken, id), expected);
        ShouldMatch(await GetMineAsync(world.CustomerToken.AccessToken), expected);

        var written = await SaveAsync(token, id, FullBody());

        ShouldMatch(written, expected);
        ShouldMatch(await GetMineAsync(world.CustomerToken.AccessToken), expected);
        Totals(written).ShouldBe([("NZD", 95000m, 71000m, 950000m, 420000m)]);
    }

    [Test]
    public async Task ACustomerWithNoAccount_HasTheEmptyNetWorth()
    {
        var world = await NominatedWorld.CreateAsync();

        var expected = await NetWorthAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        ShouldMatch(await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId), expected);
        ShouldMatch(await GetMineAsync(world.CustomerToken.AccessToken), expected);
    }

    /// <summary>The three fields of R22 of <c>GET /users/customers/{id}/net-worth</c>.</summary>
    private static async Task<JsonObject> NetWorthAsync(string token, Guid customerId)
    {
        var item = await ReadAsync(await Send(HttpMethod.Get, $"/users/customers/{customerId}/net-worth", token));
        return new JsonObject
        {
            ["currencies"] = Node(item.GetProperty("currencies")),
            ["folded"] = Node(item.GetProperty("folded")),
            ["byCustodyMode"] = Node(item.GetProperty("breakdowns").GetProperty("byCustodyMode"))
        };
    }

    private static void ShouldMatch(JsonElement item, JsonObject expected)
    {
        item.TryGetProperty("netWorth", out var read).ShouldBeTrue("netWorth");
        var netWorth = Node(read)!.AsObject();
        netWorth["asOf"]!.GetValue<DateTimeOffset>().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        netWorth.Remove("asOf");
        netWorth.ToJsonString().ShouldBe(expected.ToJsonString());
    }

    private static JsonNode? Node(JsonElement element) => JsonNode.Parse(element.GetRawText());
}
