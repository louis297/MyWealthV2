using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R22, R23: <c>POST /transactions</c> refuses each type that has its own route, at
/// <c>errors.Type</c> with the message that names the types it still takes, on both custody modes.
/// </summary>
[Parallelizable]
public class SharedRouteTests : TestBase
{
    internal const string TypeMessage =
        "Type must be Interest, CloseOut, Opening, OpeningHoldings, Buy, Sell, StockIn, StockOut, Split, Bonus, or Scrip.";

    private const string BookedAt = "2026-09-24T09:00:00Z";

    private static IEnumerable<TestCaseData> MovedTypes()
    {
        foreach (var custodyMode in new[] { "External", "Custodial" })
        {
            yield return new TestCaseData("TransferIn", 10m, custodyMode);
            yield return new TestCaseData("TransferOut", -10m, custodyMode);
        }
    }

    [TestCaseSource(nameof(MovedTypes))]
    public async Task AMovedType_Returns400OnType_WithTheTypesTheRouteStillTakes(string type, decimal amount, string custodyMode)
    {
        var world = await WorldAsync("NZD", "NZD");
        var accountId = custodyMode == "External"
            ? world.AccountId
            : await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        var body = SharedBody(accountId, type, amount);
        var key = Guid.NewGuid();

        var errors = await CustodialHttp.ErrorsAsync(
            await CustodialHttp.PostAsync(world.Token, body, HandEntryHttp.SharedPath, key));

        errors["Type"].ShouldBe([TypeMessage]);
        (await CustodialHttp.TransactionCountAsync(accountId)).ShouldBe(0);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    /// <summary>The body <c>POST /transactions</c> took for a type before the type moved.</summary>
    internal static Dictionary<string, object?> SharedBody(Guid accountId, string type, decimal amount) => new()
    {
        ["accountId"] = accountId,
        ["type"] = type,
        ["amount"] = amount,
        ["bookedAt"] = BookedAt
    };
}
