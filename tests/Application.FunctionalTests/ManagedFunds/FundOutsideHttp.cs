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

    /// <summary>A fund of <paramref name="tenantId"/> with an active bank account and an active safekeeping account in
    /// <paramref name="currency"/>, written straight to the database: what a flow of a Customer must never read.</summary>
    public static async Task<(ManagedFund Fund, ClientMoneyAccount Bank, SafekeepingAccount Safekeeping)> InsertFundAsync(
        int tenantId, string currency = "USD", string name = "North Balanced Fund")
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var catalogCurrency = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == currency);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fund = ManagedFund.Open(tenantId, name, catalogCurrency, today, null, null, today);
        fund.CreatedBy = "test";
        db.ManagedFunds.Add(fund);
        await db.SaveChangesAsync();
        var bank = ClientMoneyAccount.Create(
            tenantId, catalogCurrency, "Harbour Bank", $"Harbour Custody - {name}", ClientMoneyHttp.UniqueNumber(), ClientMoneyHttp.Connection,
            managedFundId: fund.Id);
        var safekeeping = SafekeepingAccount.Create(
            tenantId, catalogCurrency, "Harbour Custody", name, SafekeepingHttp.UniqueNumber(), SafekeepingHttp.Connection,
            managedFundId: fund.Id);
        bank.CreatedBy = safekeeping.CreatedBy = "test";
        db.ClientMoneyAccounts.Add(bank);
        db.SafekeepingAccounts.Add(safekeeping);
        await db.SaveChangesAsync();
        return (fund, bank, safekeeping);
    }
}
