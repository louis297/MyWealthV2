using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R24: once every type has its own route, <c>POST /transactions</c> is unmapped. A
/// <c>POST</c> to <c>/transactions</c> answers 405, with or without a Bearer: there is no endpoint left to authorize.
/// </summary>
[Parallelizable]
public class SharedRouteTests : TestBase
{
    private const string BookedAt = "2026-09-24T09:00:00Z";

    /// <summary>The refusal of the route before it was removed (R22), read by the test of a Dividend there.</summary>
    internal const string TypeMessage = "POST /transactions takes no type. Each type has its own route under /transactions.";

    private static IEnumerable<TestCaseData> FormerTypes() =>
        new[]
        {
            "TransferIn", "TransferOut", "Interest", "CloseOut", "Opening", "OpeningHoldings", "Buy", "Sell", "StockIn",
            "StockOut", "Split", "Bonus", "Scrip", "Dividend", "Fee", "Adjustment", "InternalTransfer", "FxConversion"
        }.Select(type => new TestCaseData(type));

    [TestCaseSource(nameof(FormerTypes))]
    public async Task APostOfAnyType_Returns405_AndWritesNothing(string type)
    {
        var world = await WorldAsync("NZD", "NZD");
        var key = Guid.NewGuid();
        var body = new Dictionary<string, object?>
        {
            ["accountId"] = world.AccountId,
            ["type"] = type,
            ["amount"] = 10m,
            ["bookedAt"] = BookedAt
        };

        var response = await TransactionHttp.Send(HttpMethod.Post, "/transactions", world.Token, body, key);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    [Test]
    public async Task APostWithoutABearer_Returns405_AndTheReadsAreStill401()
    {
        var post = await TransactionHttp.Send(
            HttpMethod.Post, "/transactions", null, new { accountId = Guid.NewGuid(), type = "TransferIn", amount = 1m });
        var get = await TransactionHttp.Send(HttpMethod.Get, "/transactions", null);

        post.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        get.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        get.Headers.Location.ShouldBeNull();
    }
}
