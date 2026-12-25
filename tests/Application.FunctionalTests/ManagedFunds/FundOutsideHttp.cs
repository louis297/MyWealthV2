using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The bank accounts and the safekeeping accounts of a fund (docs/features/managed-funds.md R17, R18).</summary>
internal static class FundOutsideHttp
{
    public const string Bank = "bank-accounts";

    public const string Safekeeping = "safekeeping-accounts";

    public static string Path(Guid tenantId, Guid fundId, string kind) => $"/tenants/{tenantId}/managed-funds/{fundId}/{kind}";

    public static object Body(string kind, string currency = "USD", string? accountNumber = null) =>
        kind == Bank
            ? new
            {
                currency,
                bankName = "Harbour Bank",
                accountName = "Harbour Custody Nominees Ltd - North Balanced Fund",
                accountNumber = accountNumber ?? ClientMoneyHttp.UniqueNumber(),
                bankConnection = ClientMoneyHttp.Connection
            }
            : new
            {
                currency,
                custodianName = "Harbour Custody",
                accountName = "North Balanced Fund",
                accountNumber = accountNumber ?? SafekeepingHttp.UniqueNumber(),
                custodianConnection = SafekeepingHttp.Connection
            };

    public static async Task<Guid> AddAsync(string systemToken, Guid tenantId, Guid fundId, string kind, string currency = "USD")
    {
        var response = await TenantHttp.Send(HttpMethod.Post, Path(tenantId, fundId, kind), systemToken, Body(kind, currency));
        return (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> GetAsync(string systemToken, Guid tenantId, Guid fundId, string kind, Guid id) =>
        await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{Path(tenantId, fundId, kind)}/{id}", systemToken), HttpStatusCode.OK);

    /// <summary>Disables or enables the row with its current <c>rowVersion</c>.</summary>
    public static async Task<HttpResponseMessage> SetActiveAsync(
        string systemToken, Guid tenantId, Guid fundId, string kind, Guid id, bool active)
    {
        var rowVersion = (await GetAsync(systemToken, tenantId, fundId, kind, id)).GetProperty("rowVersion").GetString();
        return await TenantHttp.Send(
            HttpMethod.Post, $"{Path(tenantId, fundId, kind)}/{id}/{(active ? "enable" : "disable")}", systemToken, new { rowVersion });
    }

    /// <summary>A fund of <paramref name="tenantId"/> with an active bank account and an active safekeeping account in USD,
    /// written straight to the database: what a flow of a Customer must never read.</summary>
    public static Task<ManagedFund> InsertFundAsync(int tenantId) => InsertFundAsync(tenantId, "North Balanced Fund", "USD");

    /// <summary>A fund with an active bank account and an active safekeeping account in each of
    /// <paramref name="currencies"/>, written straight to the database.</summary>
    public static async Task<ManagedFund> InsertFundAsync(int tenantId, string name, params string[] currencies)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var baseCurrency = await CurrencyAsync(db, currencies.FirstOrDefault() ?? "NZD");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fund = ManagedFund.Open(tenantId, name, baseCurrency, today, null, null, today);
        fund.CreatedBy = "test";
        db.ManagedFunds.Add(fund);
        await db.SaveChangesAsync();
        foreach (var code in currencies)
        {
            var currency = await CurrencyAsync(db, code);
            var bank = ClientMoneyAccount.Create(
                tenantId, currency, "Harbour Bank", "Harbour Custody - managed fund", ClientMoneyHttp.UniqueNumber(), ClientMoneyHttp.Connection,
                managedFundId: fund.Id);
            var safekeeping = SafekeepingAccount.Create(
                tenantId, currency, "Harbour Custody", "Managed fund", SafekeepingHttp.UniqueNumber(), SafekeepingHttp.Connection,
                managedFundId: fund.Id);
            bank.CreatedBy = safekeeping.CreatedBy = "test";
            db.ClientMoneyAccounts.Add(bank);
            db.SafekeepingAccounts.Add(safekeeping);
        }

        await db.SaveChangesAsync();
        return fund;
    }

    /// <summary>The active bank account of the fund in <paramref name="currency"/>.</summary>
    public static async Task<ClientMoneyAccount> BankAccountAsync(ManagedFund fund, string currency = "USD")
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.ManagedFundId == fund.Id && row.Currency == currency && row.IsActive);
    }

    /// <summary>The active safekeeping account of the fund in <paramref name="currency"/>.</summary>
    public static async Task<SafekeepingAccount> SafekeepingAccountAsync(ManagedFund fund, string currency = "USD")
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.SafekeepingAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.ManagedFundId == fund.Id && row.Currency == currency && row.IsActive);
    }

    private static Task<Currency> CurrencyAsync(ApplicationDbContext db, string code) =>
        db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == code);
}
