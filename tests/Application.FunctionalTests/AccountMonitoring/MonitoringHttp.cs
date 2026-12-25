using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Helpers for the routes of account monitoring (docs/features/account-monitoring.md §8).</summary>
internal static class MonitoringHttp
{
    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    /// <summary><c>POST /monitoring-alerts</c>: an alert by hand.</summary>
    public static Task<HttpResponseMessage> RaiseAsync(string accessToken, Guid customerId, string? note = "A sample note.", Guid? accountId = null) =>
        Send(HttpMethod.Post, "/monitoring-alerts", accessToken, new { customerId, accountId, note });

    /// <summary>Raises an alert by hand and returns its id.</summary>
    public static async Task<Guid> RaisedAsync(string accessToken, Guid customerId, string note = "A sample note.", Guid? accountId = null)
    {
        var response = await RaiseAsync(accessToken, customerId, note, accountId);
        return await IdAsync(response);
    }

    public static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await Send(HttpMethod.Get, path, accessToken);
        return await JsonAsync(response);
    }

    /// <summary>The ids of the items of a list, in their order.</summary>
    public static async Task<Guid[]> IdsAsync(string accessToken, string path) =>
        (await GetAsync(accessToken, path)).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(status, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static async Task<Guid> IdAsync(HttpResponseMessage response) =>
        (await JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();

    /// <summary>The messages of <c>errors.{field}</c> of a 400.</summary>
    public static async Task<string[]> ErrorsAsync(HttpResponseMessage response, string field)
    {
        var json = await JsonAsync(response, HttpStatusCode.BadRequest);
        return json.TryGetProperty("errors", out var errors) && errors.TryGetProperty(field, out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    /// <summary>How many alerts the database holds, of every Tenant.</summary>
    public static async Task<int> AlertCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.MonitoringAlerts.IgnoreQueryFilters().CountAsync();
    }
}

/// <summary>Account-monitoring §9.1: gives a Customer an alert of a rule straight in the database, through the Domain
/// type, for the tests of the reads and the closing.</summary>
internal static class MonitoringFixture
{
    /// <summary>An alert of <paramref name="rule"/> about the subject <paramref name="subjectPublicId"/> (a Transaction, a
    /// withdrawal or an in-kind transfer, by the rule) of the Customer of its Account.</summary>
    public static async Task<Guid> RaiseAlertAsync(
        MonitoringRule rule,
        Guid subjectPublicId,
        string detailJson = """{"sample":true}""",
        RiskBand band = RiskBand.Low,
        DateTimeOffset? at = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        int subjectId;
        int accountId;
        switch (MonitoringAlert.SubjectKindOf(rule))
        {
            case AlertSubjectKind.Transaction:
                var transaction = await db.Transactions.IgnoreQueryFilters().Include(row => row.CashLegs)
                    .SingleAsync(row => row.PublicId == subjectPublicId);
                (subjectId, accountId) = (transaction.Id, transaction.CashLegs.First().AccountId);
                break;
            case AlertSubjectKind.Withdrawal:
                var withdrawal = await db.Withdrawals.IgnoreQueryFilters().SingleAsync(row => row.PublicId == subjectPublicId);
                (subjectId, accountId) = (withdrawal.Id, withdrawal.AccountId);
                break;
            default:
                var transfer = await db.InKindTransfers.IgnoreQueryFilters().SingleAsync(row => row.PublicId == subjectPublicId);
                (subjectId, accountId) = (transfer.Id, transfer.AccountId);
                break;
        }

        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == accountId);
        var alert = MonitoringAlert.Raise(
            account.TenantId, account.CustomerId!.Value, accountId, rule, subjectId, band, detailJson, at ?? DateTimeOffset.UtcNow);
        alert.CreatedBy = "test";
        db.MonitoringAlerts.Add(alert);
        await db.SaveChangesAsync();
        return alert.PublicId;
    }
}
