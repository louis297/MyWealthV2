using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.LedgerReplays;

/// <summary>Helpers for the ledger replay functional tests (docs/features/ledger-replay.md §10).</summary>
internal static class LedgerReplayHttp
{
    public const string RepairPath = "/ledger-replays";

    public static Task<HttpResponseMessage> SendRepairAsync(string? accessToken, object body) =>
        TenantHttp.Send(HttpMethod.Post, RepairPath, accessToken, body);

    public static object Body(Guid tenantId, Guid? accountId = null, Guid? instrumentId = null) =>
        new { tenantId, accountId, instrumentId };

    /// <summary>A ledger repair as a SystemAdmin, asserted 200.</summary>
    public static async Task<JsonElement> RepairAsync(Guid tenantId, Guid? accountId = null, Guid? instrumentId = null)
    {
        var system = await TenantHttp.SignInSystemAdmin();
        return await ReadOkAsync(await SendRepairAsync(system.AccessToken, Body(tenantId, accountId, instrumentId)));
    }

    public static async Task<JsonElement> ReadOkAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static string ListPath(string? tenantId, string? accountId = null, string? instrumentId = null, int? page = null, int? pageSize = null)
    {
        var query = new List<string>();
        void Add(string name, string? value)
        {
            if (value is not null)
            {
                query.Add($"{name}={Uri.EscapeDataString(value)}");
            }
        }

        Add("tenantId", tenantId);
        Add("accountId", accountId);
        Add("instrumentId", instrumentId);
        Add("page", page?.ToString());
        Add("pageSize", pageSize?.ToString());
        return query.Count == 0 ? RepairPath : $"{RepairPath}?{string.Join('&', query)}";
    }

    public static Task<HttpResponseMessage> GetListAsync(
        string? accessToken, string? tenantId, string? accountId = null, string? instrumentId = null, int? page = null, int? pageSize = null) =>
        TenantHttp.Send(HttpMethod.Get, ListPath(tenantId, accountId, instrumentId, page, pageSize), accessToken);

    public static Task<HttpResponseMessage> GetItemAsync(string? accessToken, Guid id) =>
        TenantHttp.Send(HttpMethod.Get, $"{RepairPath}/{id}", accessToken);

    /// <summary>The list as a SystemAdmin, asserted 200.</summary>
    public static async Task<JsonElement> ListAsync(
        Guid tenantId, Guid? accountId = null, Guid? instrumentId = null, int? page = null, int? pageSize = null)
    {
        var system = await TenantHttp.SignInSystemAdmin();
        return await ReadOkAsync(await GetListAsync(
            system.AccessToken, tenantId.ToString(), accountId?.ToString(), instrumentId?.ToString(), page, pageSize));
    }

    /// <summary>One record as a SystemAdmin, asserted 200.</summary>
    public static async Task<JsonElement> ItemAsync(Guid id)
    {
        var system = await TenantHttp.SignInSystemAdmin();
        return await ReadOkAsync(await GetItemAsync(system.AccessToken, id));
    }

    public static List<JsonElement> Items(JsonElement list) => list.GetProperty("items").EnumerateArray().ToList();

    /// <summary>The SystemAdmin of the functional host, as <c>ranBy</c> names it.</summary>
    public static async Task<(Guid Id, string Name)> SystemAdminAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Email == MyWealthV2.Infrastructure.Identity.DevelopmentIdentitySeeder.SystemAdminEmail);
        return (user.PublicId, user.Name);
    }

    public static List<JsonElement> Rebuilt(JsonElement result) => result.GetProperty("rebuilt").EnumerateArray().ToList();

    public static List<JsonElement> NotRebuilt(JsonElement result) => result.GetProperty("notRebuilt").EnumerateArray().ToList();

    public static Guid AccountOf(JsonElement row) => row.GetProperty("account").GetProperty("id").GetGuid();

    public static Guid InstrumentOf(JsonElement row) => row.GetProperty("instrument").GetProperty("id").GetGuid();

    /// <summary>The stored cost of the security leg of a Transaction.</summary>
    public static async Task<decimal> LegCostAsync(Guid transactionId) => (await LegAsync(transactionId)).Cost;

    public static async Task<(decimal Quantity, decimal Cost, DateTimeOffset LastModified, string? LastModifiedBy, byte[] RowVersion)> LegAsync(
        Guid transactionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var leg = await (
                from row in db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking()
                join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on row.TransactionId equals transaction.Id
                where transaction.PublicId == transactionId
                select new { row.Quantity, row.CostAmount, row.LastModified, row.LastModifiedBy, row.RowVersion })
            .SingleAsync();
        return (leg.Quantity, leg.CostAmount, leg.LastModified, leg.LastModifiedBy, leg.RowVersion);
    }

    /// <summary>The <c>Holdings</c> row of a holding, or none.</summary>
    public static async Task<(decimal Quantity, decimal Cost)?> HoldingAsync(Guid accountId, Guid instrumentId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await (
                from holding in db.Holdings.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters() on holding.AccountId equals account.Id
                join instrument in db.Instruments.IgnoreQueryFilters() on holding.InstrumentId equals instrument.Id
                where account.PublicId == accountId && instrument.PublicId == instrumentId
                select new { holding.Quantity, holding.CostAmount })
            .SingleOrDefaultAsync();
        return row is null ? null : (row.Quantity, row.CostAmount);
    }

    public static async Task<int> RecordCountAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.LedgerReplays.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
    }

    /// <summary>The leg rows of one Transaction, in the order of <c>replayedAt</c> (ledger-replay R24).</summary>
    public static async Task<List<(decimal CostBefore, decimal CostAfter)>> LegRowsAsync(Guid transactionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await (
                from leg in db.LedgerReplayLegs.IgnoreQueryFilters().AsNoTracking()
                join replay in db.LedgerReplays.IgnoreQueryFilters().AsNoTracking() on leg.LedgerReplayId equals replay.Id
                join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on leg.TransactionId equals transaction.Id
                where transaction.PublicId == transactionId
                orderby replay.ReplayedAt, replay.Id
                select new { leg.CostBefore, leg.CostAfter })
            .ToListAsync();
        return rows.Select(row => (row.CostBefore, row.CostAfter)).ToList();
    }

    /// <summary>Sets the cost of the security leg of a Transaction straight in the database.</summary>
    public static async Task SetLegCostAsync(Guid transactionId, decimal cost)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = await db.Transactions.IgnoreQueryFilters().Where(row => row.PublicId == transactionId).Select(row => row.Id).SingleAsync();
        await db.TransactionSecurityLegs.IgnoreQueryFilters().Where(row => row.TransactionId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.CostAmount, cost));
    }

    /// <summary>Sets the <c>Holdings</c> row of a holding straight in the database.</summary>
    public static async Task SetHoldingAsync(Guid accountId, Guid instrumentId, decimal quantity, decimal cost)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().Where(row => row.PublicId == accountId).Select(row => row.Id).SingleAsync();
        var instrument = await db.Instruments.IgnoreQueryFilters().Where(row => row.PublicId == instrumentId).Select(row => row.Id).SingleAsync();
        (await db.Holdings.IgnoreQueryFilters().Where(row => row.AccountId == account && row.InstrumentId == instrument)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.Quantity, quantity).SetProperty(row => row.CostAmount, cost)))
            .ShouldBe(1);
    }

    /// <summary>
    /// Everything of the tenant that a ledger replay must leave as it is (ledger-replay R3, R6, R19): every Transaction
    /// header with its <c>rowVersion</c>, every cash leg, the quantity of every security leg, the cost and the
    /// <c>rowVersion</c> of every security leg not in <paramref name="restated"/>, and the outbox.
    /// </summary>
    public static async Task<string> UntouchedStateAsync(int tenantId, params Guid[] restated)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var restatedIds = await db.Transactions.IgnoreQueryFilters().Where(row => restated.Contains(row.PublicId))
            .Select(row => row.Id).ToListAsync();
        var transactions = await db.Transactions.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id)
            .Select(row => new { row.Id, row.Type, row.BookedAt, row.ReversedByTransactionId, row.LastModified, row.RowVersion })
            .ToListAsync();
        var cash = await db.TransactionCashLegs.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.AccountId, row.Amount, row.Currency, row.RowVersion }).ToListAsync();
        var security = await db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking().Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.Id)
            .Select(row => new
            {
                row.Id,
                row.TransactionId,
                row.Quantity,
                row.CostCurrency,
                Cost = restatedIds.Contains(row.TransactionId) ? (decimal?)null : row.CostAmount,
                RowVersion = restatedIds.Contains(row.TransactionId) ? null : row.RowVersion
            })
            .ToListAsync();
        var outbox = await db.OutboxMessages.AsNoTracking().CountAsync();
        var idempotency = await db.IdempotencyRecords.IgnoreQueryFilters().AsNoTracking().CountAsync();
        return JsonSerializer.Serialize(new { transactions, cash, security, outbox, idempotency });
    }

    /// <summary>
    /// Example 1 of §1.1 on an External USD account: S1 and S2 in, S3 out, S1 reversed as before the reversal guard, then
    /// S5 in. With <paramref name="accountId"/> it is written on that account.
    /// </summary>
    public static async Task<Example1World> Example1Async(
        string token, Guid customerId, string name = "E1", string symbol = "AAA", Guid? accountId = null)
    {
        var account = accountId ?? await AccountHttp.OpenAccountAsync(token, customerId, name, "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, symbol, "USD", price: null);
        var s = new Dictionary<string, Guid>
        {
            ["S1"] = await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-02-02T01:00:00Z", cost: 1000m)),
            ["S2"] = await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-02-03T01:00:00Z", cost: 2000m)),
            ["S3"] = await PostAsync(token, Security(account, "StockOut", aaa, 100m, "2026-02-04T01:00:00Z"))
        };
        s["S4"] = await InsertReversalBeforeTheGuardAsync(s["S1"], new DateTimeOffset(2026, 2, 5, 1, 0, 0, TimeSpan.Zero));
        // Written as before the entry check: through the route it would rebuild the holding.
        s["S5"] = await LedgerChecks.PostedBeforeTheEntryCheck.InsertSecurityAsync(account, "StockIn", aaa, 10m, "2026-02-06T01:00:00Z", cost: 100m);
        return new Example1World(account, aaa, s);
    }

    /// <summary>Example 4 of §1.1 on an External USD account: D1 and D2 in, D3 out, D1 reversed as before the reversal
    /// guard. The legs sum to 0 / −450 and there is no <c>Holdings</c> row.</summary>
    public static async Task<Example1World> Example4Async(string token, Guid customerId, string name = "E4")
    {
        var account = await AccountHttp.OpenAccountAsync(token, customerId, name, "Brokerage", "USD");
        var ddd = await CustodialHttp.CreateInstrumentAsync(token, "DDD", "USD", price: null);
        var d = new Dictionary<string, Guid>
        {
            ["D1"] = await PostAsync(token, Security(account, "StockIn", ddd, 100m, "2026-02-02T01:00:00Z", cost: 1000m)),
            ["D2"] = await PostAsync(token, Security(account, "StockIn", ddd, 100m, "2026-02-03T01:00:00Z", cost: 100m)),
            ["D3"] = await PostAsync(token, Security(account, "StockOut", ddd, 100m, "2026-02-04T01:00:00Z"))
        };
        d["D4"] = await InsertReversalBeforeTheGuardAsync(d["D1"], new DateTimeOffset(2026, 2, 5, 1, 0, 0, TimeSpan.Zero));
        return new Example1World(account, ddd, d);
    }
}

internal sealed record Example1World(Guid AccountId, Guid InstrumentId, IReadOnlyDictionary<string, Guid> S);
