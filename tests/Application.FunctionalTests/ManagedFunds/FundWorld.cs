using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Orders;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// The managed funds test world (docs/features/managed-funds.md §10): a Tenant with two TenantAdmins, a
/// ComplianceOfficer, an Adviser (Ann) with a Customer (Ned), a second Adviser with a Customer (Olga), and an Open fund
/// that has an active bank account and an active safekeeping account in each currency it is asked for, and no account.
/// </summary>
internal sealed record FundWorld(NominatedWorld People, ManagedFund Fund, string Officer, string System)
{
    public Tenant Tenant => People.Tenant;
    public string Admin => People.TenantAdmin.AccessToken;
    public string SecondAdmin => People.SecondTenantAdmin.AccessToken;
    public string Adviser => People.AdviserToken.AccessToken;
    public string Customer => People.CustomerToken.AccessToken;
    public Guid FundId => Fund.PublicId;

    public static Task<FundWorld> CreateAsync(params string[] currencies) =>
        ForAsync("North Advisory", "north-advisory", currencies);

    public static async Task<FundWorld> ForAsync(string name, string code, params string[] currencies)
    {
        var people = await NominatedWorld.CreateAsync(name, code);
        var officer = await TestApp.CreatePersonAsync(
            UserRole.ComplianceOfficer, "Olu Officer", $"olu@{code}.example", "Password1!", people.Tenant.Id);
        var fund = await FundOutsideHttp.InsertFundAsync(people.Tenant.Id, "North Balanced Fund", currencies);
        return new FundWorld(
            people, fund, (await TestApp.IssueAccessTokenAsync(officer)).AccessToken, (await TenantHttp.SignInSystemAdmin()).AccessToken);
    }

    /// <summary>Opens a fund account through its route, as the TenantAdmin.</summary>
    public Task<Guid> OpenAsync(string currency = "USD", string? name = null, Guid? fundId = null) =>
        FundAccountHttp.OpenAsync(Admin, fundId ?? FundId, currency, name);
}

/// <summary>A fund account through its routes and, for what no route can make yet, straight in the database.</summary>
internal static class FundAccountHttp
{
    public static Task<HttpResponseMessage> PostAsync(string? accessToken, Guid fundId, object body) =>
        TenantHttp.Send(HttpMethod.Post, $"{FundHttp.Path}/{fundId}/accounts", accessToken, body);

    public static async Task<Guid> OpenAsync(string accessToken, Guid fundId, string currency = "USD", string? name = null)
    {
        var response = await PostAsync(accessToken, fundId, name is null ? new { currency } : new { currency, name });
        return (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> ItemAsync(string accessToken, Guid accountId) =>
        await FundHttp.JsonAsync(await AccountHttp.Send(HttpMethod.Get, $"/accounts/{accountId}", accessToken), HttpStatusCode.OK);

    public static async Task<string> RowVersionAsync(string accessToken, Guid accountId) =>
        (await ItemAsync(accessToken, accountId)).GetProperty("rowVersion").GetString()!;

    /// <summary>Closes or reopens the account with its current <c>rowVersion</c>.</summary>
    public static async Task<HttpResponseMessage> SetOpenAsync(string accessToken, Guid accountId, bool open) =>
        await AccountHttp.Send(
            HttpMethod.Post, $"/accounts/{accountId}/{(open ? "reopen" : "close")}", accessToken,
            new { rowVersion = await RowVersionAsync(accessToken, accountId) });

    public static async Task<JsonElement> ListAsync(string accessToken, string query) =>
        await FundHttp.JsonAsync(await AccountHttp.Send(HttpMethod.Get, $"/accounts{query}", accessToken), HttpStatusCode.OK);

    /// <summary>The cash of the account, by its route.</summary>
    public static async Task<decimal> CashAsync(string accessToken, Guid accountId) =>
        (await FundHttp.JsonAsync(await AccountHttp.Send(HttpMethod.Get, $"/accounts/{accountId}/cash-balance", accessToken), HttpStatusCode.OK))
        .GetProperty("cashBalance").GetDecimal();

    /// <summary>Cash on any account, by a <c>TransferIn</c> written straight to the database.</summary>
    public static async Task<Guid> AddCashAsync(Guid accountId, decimal amount, DateTimeOffset? bookedAt = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var transaction = Transaction.Post(
            account.TenantId, account.Id, TransactionType.TransferIn, amount, account.Currency, bookedAt ?? DateTimeOffset.UtcNow.AddMinutes(-10),
            memo: null, reference: null, TransactionSource.Manual, currentCashSum: 0m, existingTransactionCount: 0);
        transaction.CreatedBy = "test";
        transaction.CashLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync();
        return transaction.PublicId;
    }

    /// <summary>The account as the database has it.</summary>
    public static async Task<Account> FindAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
    }

    /// <summary>A <c>Placed</c> buy order on the account, written straight to the database.</summary>
    public static async Task AddOrderAsync(Guid accountId, Guid instrumentId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var instrument = await db.Instruments.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == instrumentId);
        var admin = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
            .FirstAsync(row => row.TenantId == account.TenantId && row.Role == UserRole.TenantAdmin);
        var order = Order.Place(
            account.TenantId, account.Id, instrument.Id, OrderSide.Buy, 1m, instrument.QuoteCurrency, 100m, DateOnly.FromDateTime(DateTime.UtcNow),
            OrderFeeTerms.None, "simulator", memo: null, admin.Id, DateTimeOffset.UtcNow);
        order.CreatedBy = "test";
        db.Orders.Add(order);
        await db.SaveChangesAsync();
    }

    /// <summary>A <c>Pending</c> entitlement of a dividend that went ex, written straight to the database.</summary>
    public static async Task AddEntitlementAsync(Guid accountId, Guid corporateActionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var action = await db.CorporateActions.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == corporateActionId);
        var entitlement = CorporateActionEntitlement.CreateDividend(
            account.TenantId, action.Id, account.Id, 10m, new Domain.CorporateActions.DividendSourceAmounts(2.6m, 0m, 0.39m),
            reinvests: false, participatingQuantity: null, DateTimeOffset.UtcNow);
        db.CorporateActionEntitlements.Add(entitlement);
        await db.SaveChangesAsync();
    }
}
