using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>Backdated entries R31: <c>security[].restated</c> and <c>ledgerReplay</c> on the Transaction item, for every
/// caller who can read the Transaction.</summary>
[Parallelizable]
public class RestatedItemTests : TestBase
{
    [TestCase("TenantAdmin")]
    [TestCase("Adviser")]
    [TestCase("Customer")]
    public async Task Example1_TheItemsSayWhatWasRestated_OnTheGetAndTheList(string reader)
    {
        var world = await BackdatedExample1Async();
        var t5 = await PostAsync(world.Token, T5(world));
        (await RecordsAsync(world.TenantId)).ShouldHaveSingleItem();
        var token = reader switch
        {
            "Adviser" => (await TestApp.IssueAccessTokenAsync(world.Adviser!)).AccessToken,
            "Customer" => (await TestApp.IssueAccessTokenAsync(world.Customer!)).AccessToken,
            _ => world.Token
        };

        var t3 = await ItemAsync(token, world.T["T3"]);
        var entry = await ItemAsync(token, t5);
        var t2 = await ItemAsync(token, world.T["T2"]);
        var listed = await ListAsync(token, world.AccountId);

        var restated = SecurityLeg(t3).GetProperty("restated");
        restated.ValueKind.ShouldBe(JsonValueKind.Object);
        restated.GetProperty("postedCost").GetDecimal().ShouldBe(-400m);
        restated.GetProperty("restatedAt").GetDateTimeOffset().ShouldBe(await ReplayedAtAsync(world.TenantId, 0));
        SecurityLeg(t3).GetProperty("cost").GetDecimal().ShouldBe(-520m);
        t3.GetProperty("ledgerReplay").ValueKind.ShouldBe(JsonValueKind.Null);
        entry.GetProperty("ledgerReplay").GetProperty("restatedLegs").GetInt32().ShouldBe(2);
        SecurityLeg(entry).GetProperty("restated").ValueKind.ShouldBe(JsonValueKind.Null);
        SecurityLeg(t2).GetProperty("restated").ValueKind.ShouldBe(JsonValueKind.Null);
        t2.GetProperty("ledgerReplay").ValueKind.ShouldBe(JsonValueKind.Null);
        foreach (var id in new[] { world.T["T2"], world.T["T3"], t5 })
        {
            var item = listed.Single(row => row.GetProperty("id").GetGuid() == id);
            var single = await ItemAsync(token, id);
            item.GetProperty("ledgerReplay").GetRawText().ShouldBe(single.GetProperty("ledgerReplay").GetRawText());
            SecurityLeg(item).GetProperty("restated").GetRawText().ShouldBe(SecurityLeg(single).GetProperty("restated").GetRawText());
        }
    }

    [Test]
    public async Task Example6_AfterTheReverse_T3KeepsItsPostedCost_WithTheLaterTime()
    {
        var world = await BackdatedExample1Async();
        var t5 = await PostAsync(world.Token, T5(world));
        var x1 = await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, t5));

        var t3 = await ItemAsync(world.Token, world.T["T3"]);
        var reversal = await ItemAsync(world.Token, x1);

        SecurityLeg(t3).GetProperty("cost").GetDecimal().ShouldBe(-400m);
        var restated = SecurityLeg(t3).GetProperty("restated");
        restated.ValueKind.ShouldBe(JsonValueKind.Object);
        restated.GetProperty("postedCost").GetDecimal().ShouldBe(-400m);
        restated.GetProperty("restatedAt").GetDateTimeOffset().ShouldBe(await ReplayedAtAsync(world.TenantId, 1));
        reversal.GetProperty("ledgerReplay").GetProperty("restatedLegs").GetInt32().ShouldBe(2);
        (await ItemAsync(world.Token, t5)).GetProperty("ledgerReplay").GetProperty("restatedLegs").GetInt32().ShouldBe(2);
    }

    private static JsonElement SecurityLeg(JsonElement item) => item.GetProperty("security").EnumerateArray().Single();

    /// <summary>The <c>replayedAt</c> of the record at <paramref name="index"/>, oldest first.</summary>
    private static async Task<DateTimeOffset> ReplayedAtAsync(int tenantId, int index)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var times = await db.LedgerReplays.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId).OrderBy(row => row.Id).Select(row => row.ReplayedAt).ToListAsync();
        return times[index];
    }

    private static async Task<JsonElement> ItemAsync(string token, Guid id)
    {
        using var item = await CustodialHttp.GetTransactionAsync(token, id);
        return item.RootElement.Clone();
    }

    private static async Task<List<JsonElement>> ListAsync(string token, Guid accountId)
    {
        var response = await TransactionHttp.Send(HttpMethod.Get, $"/transactions?accountId={accountId}&pageSize=50", token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("items").EnumerateArray().Select(item => item.Clone()).ToList();
    }
}
