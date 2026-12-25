using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The managed fund routes (docs/features/managed-funds.md §8).</summary>
internal static class FundHttp
{
    public const string Path = "/managed-funds";

    public static readonly DateOnly StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(40);

    public static object Body(
        string? name = "North Balanced Fund",
        string? baseCurrency = "NZD",
        DateOnly? startDate = null,
        string? supervisorName = "Harbour Supervisors Limited",
        string? custodianName = "Harbour Custody Nominees Limited") => new
        {
            name,
            baseCurrency,
            startDate = startDate ?? StartDate,
            supervisorName,
            custodianName
        };

    public static async Task<Guid> OpenAsync(string accessToken, string name = "North Balanced Fund", string baseCurrency = "NZD")
    {
        var response = await TenantHttp.Send(HttpMethod.Post, Path, accessToken, Body(name, baseCurrency));
        return (await JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> GetAsync(string accessToken, Guid fundId) =>
        await JsonAsync(await TenantHttp.Send(HttpMethod.Get, $"{Path}/{fundId}", accessToken), HttpStatusCode.OK);

    public static async Task<string> RowVersionAsync(string accessToken, Guid fundId) =>
        (await GetAsync(accessToken, fundId)).GetProperty("rowVersion").GetString()!;

    /// <summary>Closes or reopens the fund with its current <c>rowVersion</c>.</summary>
    public static async Task<HttpResponseMessage> SetOpenAsync(string accessToken, Guid fundId, bool open) =>
        await TenantHttp.Send(
            HttpMethod.Post,
            $"{Path}/{fundId}/{(open ? "reopen" : "close")}",
            accessToken,
            new { rowVersion = await RowVersionAsync(accessToken, fundId) });

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(expected, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    /// <summary>The text of a field; null when it is null or the item has no such field.</summary>
    public static string? Text(JsonElement item, string field) =>
        item.TryGetProperty(field, out var value) && value.ValueKind != JsonValueKind.Null ? value.GetString() : null;

    /// <summary>The answer is 400 with <paramref name="message"/> as the only message of <paramref name="field"/>.</summary>
    public static async Task ShouldRefuseAsync(HttpResponseMessage response, string field, string message)
    {
        var problem = await JsonAsync(response, HttpStatusCode.BadRequest);
        JsonElement messages = default;
        (problem.TryGetProperty("errors", out var errors) && errors.TryGetProperty(field, out messages)).ShouldBeTrue(problem.ToString());
        messages.EnumerateArray().Select(row => row.GetString()).ShouldBe([message]);
    }

    /// <summary>A fund account written straight to the database, with no bank account behind it.</summary>
    public static async Task<Guid> InsertAccountAsync(Guid fundId, string currency, AccountStatus status = AccountStatus.Open)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == fundId);
        var catalogCurrency = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == currency);
        var account = Account.CreateForFund(fund.TenantId, fund.Id, $"{fund.Name} {currency}", catalogCurrency,
            scope.ServiceProvider.GetRequiredService<IDepositReferenceSource>().Next());
        if (status == AccountStatus.Closed)
        {
            account.Close();
        }

        account.CreatedBy = "test";
        db.Accounts.Add(account);
        await db.SaveChangesAsync();
        return account.PublicId;
    }

    public static async Task<int> CountAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ManagedFunds.IgnoreQueryFilters().CountAsync(row => row.TenantId == tenantId);
    }
}
