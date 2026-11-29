using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>Helpers for the backdated entries functional tests (docs/features/backdated-entries.md §10).</summary>
internal static class BackdatedHttp
{
    public const string TransferPath = "/transactions/transfer";
    public const string FxPath = "/transactions/fx";
    public const string DividendPath = "/transactions/dividend";

    /// <summary>R35: the sentence of a refusal under the empty <c>errors</c> key; a 400 with no problem code.</summary>
    public static async Task<string[]> RefusalAsync(HttpResponseMessage response) =>
        (await CustodialHttp.ErrorsAsync(response))[string.Empty];

    public static async Task<Guid> CreatedAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    public static Dictionary<string, object?> Transfer(Guid from, Guid to, decimal amount, string bookedAt) => new()
    {
        ["fromAccountId"] = from,
        ["toAccountId"] = to,
        ["amount"] = amount,
        ["bookedAt"] = bookedAt
    };

    public static Dictionary<string, object?> Conversion(Guid from, Guid to, decimal sellAmount, decimal buyAmount, string bookedAt) => new()
    {
        ["fromAccountId"] = from,
        ["toAccountId"] = to,
        ["sellAmount"] = sellAmount,
        ["buyAmount"] = buyAmount,
        ["bookedAt"] = bookedAt
    };

    public static Dictionary<string, object?> Dividend(Guid accountId, Guid instrumentId, decimal quantity, decimal grossAmount, string bookedAt) => new()
    {
        ["accountId"] = accountId,
        ["instrumentId"] = instrumentId,
        ["quantity"] = quantity,
        ["grossAmount"] = grossAmount,
        ["taxSource"] = "Foreign",
        ["bookedAt"] = bookedAt
    };

    /// <summary>Everything of the tenant a refused request must leave as it is: the Transactions, every leg, the
    /// <c>Holdings</c> rows, the idempotency records and the ledger replay records.</summary>
    public static async Task<string> TenantStateAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var transactions = await db.Transactions.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.BookedAt, row.ReversedByTransactionId, row.RowVersion }).ToListAsync();
        var cash = await db.TransactionCashLegs.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Amount }).ToListAsync();
        var security = await db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Quantity, row.CostAmount, row.RowVersion }).ToListAsync();
        var holdings = await db.Holdings.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Quantity, row.CostAmount }).ToListAsync();
        var idempotency = await db.IdempotencyRecords.IgnoreQueryFilters().AsNoTracking().CountAsync(row => row.TenantId == tenantId);
        var replays = await db.LedgerReplays.IgnoreQueryFilters().AsNoTracking().CountAsync(row => row.TenantId == tenantId);
        return JsonSerializer.Serialize(new { transactions, cash, security, holdings, idempotency, replays });
    }

    public static async Task<int> ReplayCountAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.LedgerReplays.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
    }
}
