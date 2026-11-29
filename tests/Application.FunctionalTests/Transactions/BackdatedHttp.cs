using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Valuations;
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

    /// <summary>The ledger replay records of a tenant, oldest first, with the PublicId of the Transaction that caused
    /// each.</summary>
    public static async Task<List<ReplayRecord>> RecordsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await (
                from replay in db.LedgerReplays.IgnoreQueryFilters().AsNoTracking()
                join cause in db.Transactions.IgnoreQueryFilters().AsNoTracking() on replay.CauseTransactionId equals cause.Id into causes
                from cause in causes.DefaultIfEmpty()
                where replay.TenantId == tenantId
                orderby replay.Id
                select new ReplayRecord(
                    replay.PublicId,
                    replay.Cause.ToString(),
                    cause == null ? null : cause.PublicId,
                    replay.RanByUserId,
                    replay.Quantity,
                    replay.CostBefore,
                    replay.CostAfter,
                    replay.ProjectionQuantityBefore,
                    replay.ProjectionCostBefore,
                    replay.RestatedLegs))
            .ToListAsync();
    }

    public static async Task<int> OutboxCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.OutboxMessages.AsNoTracking().CountAsync();
    }

    /// <summary>What a ledger replay leaves as it is on the named Transactions: the header with its
    /// <c>rowVersion</c>, every cash leg, and the quantity of every security leg.</summary>
    public static async Task<string> FactsAsync(params Guid[] transactionIds)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var ids = await db.Transactions.IgnoreQueryFilters().Where(row => transactionIds.Contains(row.PublicId))
            .Select(row => row.Id).ToListAsync();
        var headers = await db.Transactions.IgnoreQueryFilters().AsNoTracking().Where(row => ids.Contains(row.Id))
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.BookedAt, row.LastModified, row.RowVersion }).ToListAsync();
        var cash = await db.TransactionCashLegs.IgnoreQueryFilters().AsNoTracking().Where(row => ids.Contains(row.TransactionId))
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Amount, row.RowVersion }).ToListAsync();
        var security = await db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking().Where(row => ids.Contains(row.TransactionId))
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Quantity, row.CostCurrency }).ToListAsync();
        return JsonSerializer.Serialize(new { headers, cash, security });
    }

    /// <summary>Backdated-entries example 1: F1 with T1…T4 in the order of the dates; the row reads 30 / 300.</summary>
    public static async Task<Backdated1World> BackdatedExample1Async()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F1", "Brokerage", "USD");
        var eee = await CustodialHttp.CreateInstrumentAsync(token, "EEE", "USD", price: null);
        var t = new Dictionary<string, Guid>
        {
            ["T1"] = await ValuationHttp.PostAsync(token, ValuationHttp.Cash(f1, "TransferIn", 5000m, "2026-03-01T01:00:00Z")),
            ["T2"] = await ValuationHttp.PostAsync(token, ValuationHttp.Trade(f1, "Buy", eee, 100m, 10.00m, "2026-03-02T01:00:00Z")),
            ["T3"] = await ValuationHttp.PostAsync(token, ValuationHttp.Trade(f1, "Sell", eee, 40m, 15.00m, "2026-03-10T01:00:00Z")),
            ["T4"] = await ValuationHttp.PostAsync(token, ValuationHttp.Trade(f1, "Sell", eee, 30m, 14.00m, "2026-03-27T01:00:00Z"))
        };
        return new Backdated1World(tenant.Id, tenant.PublicId, token, customer.PublicId, f1, eee, t)
        {
            Adviser = adviser,
            Customer = customer
        };
    }

    /// <summary>The entry T5 of example 1: a Buy of 100 at 16.00 booked 5 March.</summary>
    public static Dictionary<string, object?> T5(Backdated1World world) =>
        ValuationHttp.Trade(world.AccountId, "Buy", world.InstrumentId, 100m, 16.00m, "2026-03-05T01:00:00Z");

    public static async Task<int> ReplayCountAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.LedgerReplays.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
    }
}

internal sealed record ReplayRecord(
    Guid Id,
    string Cause,
    Guid? CauseTransactionId,
    int? RanByUserId,
    decimal Quantity,
    decimal CostBefore,
    decimal CostAfter,
    decimal? ProjectionQuantityBefore,
    decimal? ProjectionCostBefore,
    int RestatedLegs);

internal sealed record Backdated1World(
    int TenantId,
    Guid TenantPublicId,
    string Token,
    Guid CustomerId,
    Guid AccountId,
    Guid InstrumentId,
    IReadOnlyDictionary<string, Guid> T)
{
    public MyWealthV2.Domain.Entities.User? Adviser { get; init; }

    public MyWealthV2.Domain.Entities.User? Customer { get; init; }
}
