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
        "POST /transactions takes no type. Each type has its own route under /transactions.";

    private const string BookedAt = "2026-09-24T09:00:00Z";

    private static IEnumerable<TestCaseData> MovedTypes()
    {
        foreach (var custodyMode in new[] { "External", "Custodial" })
        {
            yield return new TestCaseData("TransferIn", 10m, custodyMode);
            yield return new TestCaseData("TransferOut", -10m, custodyMode);
            yield return new TestCaseData("Interest", 10m, custodyMode);
            yield return new TestCaseData("Opening", 10m, custodyMode);
            yield return new TestCaseData("CloseOut", -10m, custodyMode);
            yield return new TestCaseData("OpeningHoldings", 0m, custodyMode);
            yield return new TestCaseData("Buy", 0m, custodyMode);
            yield return new TestCaseData("Sell", 0m, custodyMode);
            yield return new TestCaseData("StockIn", 0m, custodyMode);
            yield return new TestCaseData("StockOut", 0m, custodyMode);
            yield return new TestCaseData("Split", 0m, custodyMode);
            yield return new TestCaseData("Bonus", 0m, custodyMode);
            yield return new TestCaseData("Scrip", 0m, custodyMode);
        }
    }

    [TestCaseSource(nameof(MovedTypes))]
    public async Task AMovedType_Returns400OnType_WithTheTypesTheRouteStillTakes(string type, decimal amount, string custodyMode)
    {
        var world = await WorldAsync("NZD", "NZD");
        var accountId = custodyMode == "External"
            ? world.AccountId
            : await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        var body = amount == 0m
            ? SharedSecurityBody(accountId, type, world.InstrumentId)
            : SharedBody(accountId, type, amount);
        var key = Guid.NewGuid();

        var errors = await CustodialHttp.ErrorsAsync(
            await CustodialHttp.PostAsync(world.Token, body, HandEntryHttp.SharedPath, key));

        errors["Type"].ShouldBe([TypeMessage]);
        (await CustodialHttp.TransactionCountAsync(accountId)).ShouldBe(0);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    /// <summary>The body <c>POST /transactions</c> took for a type of one Instrument before the type moved.</summary>
    internal static Dictionary<string, object?> SharedSecurityBody(Guid accountId, string type, Guid instrumentId) => new()
    {
        ["accountId"] = accountId,
        ["type"] = type,
        ["security"] = new[] { new { instrumentId, quantity = 1m, price = 2m } },
        ["bookedAt"] = BookedAt
    };

    /// <summary>The body <c>POST /transactions</c> took for a type before the type moved.</summary>
    internal static Dictionary<string, object?> SharedBody(Guid accountId, string type, decimal amount) => new()
    {
        ["accountId"] = accountId,
        ["type"] = type,
        ["amount"] = amount,
        ["bookedAt"] = BookedAt
    };
}
