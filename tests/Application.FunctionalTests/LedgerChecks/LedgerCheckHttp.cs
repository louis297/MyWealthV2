using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.LedgerChecks;

/// <summary>Helpers for the ledger check functional tests (docs/features/ledger-check.md §10).</summary>
internal static class LedgerCheckHttp
{
    public static string Path(Guid tenantId, string? accountId = null) =>
        accountId is null
            ? $"/tenants/{tenantId}/ledger-check"
            : $"/tenants/{tenantId}/ledger-check?accountId={Uri.EscapeDataString(accountId)}";

    public static Task<HttpResponseMessage> GetAsync(string? accessToken, Guid tenantId, string? accountId = null) =>
        TenantHttp.Send(HttpMethod.Get, Path(tenantId, accountId), accessToken);

    /// <summary>The check as a SystemAdmin, asserted 200.</summary>
    public static async Task<JsonElement> ReadAsync(Guid tenantId, Guid? accountId = null)
    {
        var system = await TenantHttp.SignInSystemAdmin();
        var response = await GetAsync(system.AccessToken, tenantId, accountId?.ToString());
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static List<JsonElement> HoldingRows(JsonElement check) => check.GetProperty("holdings").EnumerateArray().ToList();

    public static List<JsonElement> AccountRows(JsonElement check) => check.GetProperty("accounts").EnumerateArray().ToList();

    public static (int Holdings, int Accounts) Checked(JsonElement check) =>
        (check.GetProperty("checked").GetProperty("holdings").GetInt32(), check.GetProperty("checked").GetProperty("accounts").GetInt32());

    public static (decimal Quantity, decimal? Cost) Figure(JsonElement figure) =>
        (figure.GetProperty("quantity").GetDecimal(),
            figure.GetProperty("cost").ValueKind == JsonValueKind.Null ? null : figure.GetProperty("cost").GetDecimal());

    public static decimal? NullableDecimal(JsonElement element) =>
        element.ValueKind == JsonValueKind.Null ? null : element.GetDecimal();

    public static Dictionary<string, object?> Security(
        Guid accountId, string type, Guid instrumentId, decimal quantity, string bookedAt, decimal? cost = null) => new()
    {
        ["accountId"] = accountId,
        ["type"] = type,
        ["bookedAt"] = bookedAt,
        ["security"] = cost is null
            ? new object[] { new { instrumentId, quantity } }
            : new object[] { new { instrumentId, quantity, cost } }
    };

    /// <summary>
    /// Reverses <paramref name="transactionId"/> straight in the database at <paramref name="bookedAt"/>, as the
    /// reverse route did before the reversal guard (ledger-write-guards Decision 1), and sets the <c>Holdings</c> row
    /// to the sum of the legs, as <c>HoldingProjection</c> does.
    /// </summary>
    public static async Task<Guid> InsertReversalBeforeTheGuardAsync(Guid transactionId, DateTimeOffset bookedAt)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var original = await db.Transactions.IgnoreQueryFilters()
            .Include(row => row.CashLegs)
            .Include(row => row.SecurityLegs)
            .SingleAsync(row => row.PublicId == transactionId);
        var cash = new Dictionary<int, decimal>();
        foreach (var accountId in original.CashLegs.Select(leg => leg.AccountId).Distinct())
        {
            cash[accountId] = await db.TransactionCashLegs.IgnoreQueryFilters()
                .Where(leg => leg.AccountId == accountId).SumAsync(leg => leg.Amount);
        }

        var reversal = original.Reverse(TransactionSource.Manual, bookedAt, cash);
        reversal.CreatedBy = "test";
        reversal.CashLegs.ForEach(leg => leg.CreatedBy = "test");
        reversal.SecurityLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(reversal);
        await db.SaveChangesAsync();

        foreach (var leg in original.SecurityLegs)
        {
            var legs = await db.TransactionSecurityLegs.IgnoreQueryFilters()
                .Where(row => row.AccountId == leg.AccountId && row.InstrumentId == leg.InstrumentId)
                .ToListAsync();
            var holding = await db.Holdings.IgnoreQueryFilters()
                .SingleOrDefaultAsync(row => row.AccountId == leg.AccountId && row.InstrumentId == leg.InstrumentId);
            var quantity = legs.Sum(row => row.Quantity);
            var cost = legs.Sum(row => row.CostAmount);
            if (holding is not null && holding.ReplaceTotals(quantity, cost, holding.CostCurrency))
            {
                db.Holdings.Remove(holding);
            }
        }

        await db.SaveChangesAsync();
        return reversal.PublicId;
    }

    /// <summary>What the read must leave as it is: the Transactions, every leg and every Holdings row of the tenant.</summary>
    public static async Task<string> LedgerStateAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var transactions = await db.Transactions.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.BookedAt, row.ReversedByTransactionId }).ToListAsync();
        var security = await db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Quantity, row.CostAmount }).ToListAsync();
        var cash = await db.TransactionCashLegs.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Amount }).ToListAsync();
        var holdings = await db.Holdings.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Quantity, row.CostAmount, row.RowVersion }).ToListAsync();
        return JsonSerializer.Serialize(new { transactions, security, cash, holdings });
    }

    /// <summary>
    /// Example 2 of ledger-check §1.1 on an External USD account named <paramref name="name"/>: B1…B7 in the order of
    /// writing, funded on 1 March so that no cash step is below 0. B6 is moved to 30 March, as the example books it.
    /// </summary>
    public static async Task<Example2World> Example2Async(string token, Guid customerId, string name = "E2")
    {
        var account = await AccountHttp.OpenAccountAsync(token, customerId, name, "Brokerage", "USD");
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);
        await PostAsync(token, Cash(account, "TransferIn", 10_000m, "2026-03-01T01:00:00Z"));
        var b = new Dictionary<string, Guid>
        {
            ["B1"] = await PostAsync(token, Trade(account, "Buy", bbb, 100m, 10.00m, "2026-03-02T01:00:00Z")),
            ["B2"] = await PostAsync(token, Trade(account, "Sell", bbb, 40m, 12.00m, "2026-03-10T01:00:00Z")),
            // From B3 on the entries are written as before the entry check: the routes now place them by date.
            ["B3"] = await InsertSecurityAsync(account, "Buy", bbb, 100m, "2026-03-05T01:00:00Z", price: 16.00m),
            ["B4"] = await InsertSecurityAsync(account, "Split", bbb, 320m, "2026-03-20T01:00:00Z"),
            ["B5"] = await InsertSecurityAsync(account, "StockIn", bbb, 30m, "2026-03-24T01:00:00Z", cost: 300m)
        };
        b["B6"] = await InsertReversalBeforeTheGuardAsync(b["B5"], new DateTimeOffset(2026, 3, 30, 1, 0, 0, TimeSpan.Zero));
        b["B7"] = await InsertSecurityAsync(account, "Sell", bbb, 90m, "2026-03-27T01:00:00Z", price: 15.00m);
        return new Example2World(account, bbb, b);
    }

    /// <summary>
    /// Example 3 of ledger-check §1.1 on an External USD account named <paramref name="name"/>: a <c>StockOut</c> and a
    /// <c>TransferOut</c>, each entered after and dated before what funds it.
    /// </summary>
    public static async Task<Example3World> Example3Async(string token, Guid customerId, string name = "E3", string symbol = "CCC")
    {
        var account = await AccountHttp.OpenAccountAsync(token, customerId, name, "Brokerage", "USD");
        var ccc = await CustodialHttp.CreateInstrumentAsync(token, symbol, "USD", price: null);
        var c1 = await PostAsync(token, Security(account, "StockIn", ccc, 50m, "2026-06-10T01:00:00Z", cost: 500m));
        // C2 and K2 are written as before the entry check, which refuses them.
        var c2 = await InsertSecurityAsync(account, "StockOut", ccc, 20m, "2026-06-01T01:00:00Z");
        var k1 = await PostAsync(token, Cash(account, "TransferIn", 1_000.00m, "2026-06-10T02:00:00Z"));
        var k2 = await InsertCashAsync(account, "TransferOut", -400.00m, "2026-06-01T02:00:00Z");
        return new Example3World(account, ccc, c1, c2, k1, k2);
    }
}

internal sealed record Example2World(Guid AccountId, Guid InstrumentId, IReadOnlyDictionary<string, Guid> B);

internal sealed record Example3World(Guid AccountId, Guid InstrumentId, Guid C1, Guid C2, Guid K1, Guid K2);
