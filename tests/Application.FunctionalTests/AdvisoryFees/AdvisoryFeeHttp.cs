using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>The advisory fee routes (docs/features/advisory-fee-accrual.md §8) and the state their tests set up.</summary>
internal static class AdvisoryFeeHttp
{
    public const string Schedules = "/fees/advisory-schedules";
    public const string Preview = "/fees/advisory-schedules/preview";
    public const string Runs = "/fees/advisory-runs";
    public const string StaleRowVersion = "AAAAAAAAAAE=";

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public static Task<HttpResponseMessage> Send(HttpMethod method, string path, string? accessToken, object? body = null) =>
        AccountHttp.Send(method, path, accessToken, body);

    public static object Band(decimal from, decimal ratePercent) => new { from, ratePercent };

    /// <summary>S1 of §1.1: 1.00 % from 0; 0.75 % from 500,000.</summary>
    public static object[] S1 => [Band(0m, 1m), Band(500000.00m, 0.75m)];

    /// <summary>S2 of §1.1: 0.90 % from 0; 0.70 % from 500,000; 0.50 % from 1,000,000.</summary>
    public static object[] S2 => [Band(0m, 0.9m), Band(500000.00m, 0.7m), Band(1000000.00m, 0.5m)];

    /// <summary>A create body, S1 unless <paramref name="bands"/> are given.</summary>
    public static Dictionary<string, object?> ScheduleBody(
        string currency, DateOnly effectiveFrom, Guid? tenantId = null, params object[] bands)
    {
        var body = new Dictionary<string, object?>
        {
            ["currency"] = currency,
            ["effectiveFrom"] = effectiveFrom.ToString("yyyy-MM-dd"),
            ["bands"] = bands.Length == 0 ? S1 : bands
        };
        if (tenantId is not null)
        {
            body["tenantId"] = tenantId;
        }

        return body;
    }

    public static Dictionary<string, object?> UpdateBody(DateOnly effectiveFrom, string? rowVersion, params object[] bands) => new()
    {
        ["effectiveFrom"] = effectiveFrom.ToString("yyyy-MM-dd"),
        ["bands"] = bands.Length == 0 ? S1 : bands,
        ["rowVersion"] = rowVersion
    };

    public static async Task<Guid> CreateScheduleAsync(
        string accessToken, string currency, DateOnly effectiveFrom, Guid? tenantId = null, params object[] bands)
    {
        var response = await Send(HttpMethod.Post, Schedules, accessToken, ScheduleBody(currency, effectiveFrom, tenantId, bands));
        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldEndWith($"{Schedules}/{id}");
        return id;
    }

    public static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    public static async Task<string> RowVersionAsync(string accessToken, Guid scheduleId) =>
        (await GetAsync(accessToken, $"{Schedules}/{scheduleId}")).GetProperty("rowVersion").GetString()!;

    public static List<Guid> Ids(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    public static async Task<int> CountSchedulesAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM [AdvisoryFeeSchedules]").SingleAsync();
    }

    /// <summary>Moves a schedule's first day straight in the database, as if time had passed.</summary>
    public static async Task MoveEffectiveFromAsync(Guid scheduleId, DateOnly effectiveFrom)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE [AdvisoryFeeSchedules] SET [EffectiveFrom] = {0} WHERE [PublicId] = {1}", effectiveFrom, scheduleId);
    }
}
