using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The management fee rate and the expenses of a managed fund, by their routes (docs/features/fund-charges.md §8).</summary>
internal static class FundChargeHttp
{
    public const string AnyRowVersion = "AAAAAAAAB9E=";

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public static string RatesPath(Guid fundId, Guid? rateId = null) => Path(fundId, "management-fee-rates", rateId);

    public static string ExpensesPath(Guid fundId, Guid? expenseId = null) => Path(fundId, "expenses", expenseId);

    /// <summary>The body of a rate, with the fields of <paramref name="with"/> added or replaced.</summary>
    public static Dictionary<string, object?> RateBody(DateOnly? effectiveFrom, decimal? ratePercent = 1m, object? with = null) =>
        With(new Dictionary<string, object?> { ["effectiveFrom"] = effectiveFrom, ["ratePercent"] = ratePercent }, with);

    /// <summary>The body of the expense of §1.1, 366 days at 20.00, with the fields of <paramref name="with"/> added or
    /// replaced.</summary>
    public static Dictionary<string, object?> ExpenseBody(DateOnly from, object? with = null) =>
        With(
            new Dictionary<string, object?>
            {
                ["name"] = "Supervisor fee, year to February 2028",
                ["amount"] = 7320.00m,
                ["from"] = from,
                ["to"] = from.AddDays(365),
                ["memo"] = "Supervisor's fee letter of 12 February 2027"
            },
            with);

    public static async Task<Guid> AddRateAsync(string accessToken, Guid fundId, DateOnly effectiveFrom, decimal ratePercent = 1m) =>
        await CreatedAsync(await TenantHttp.Send(HttpMethod.Post, RatesPath(fundId), accessToken, RateBody(effectiveFrom, ratePercent)));

    public static async Task<Guid> EnterExpenseAsync(string accessToken, Guid fundId, DateOnly from, object? with = null) =>
        await CreatedAsync(await TenantHttp.Send(HttpMethod.Post, ExpensesPath(fundId), accessToken, ExpenseBody(from, with)));

    /// <summary>Approves, or stops, the expense with its current <c>rowVersion</c>.</summary>
    public static async Task<HttpResponseMessage> MoveAsync(string accessToken, Guid fundId, Guid expenseId, string move, object? with = null) =>
        await TenantHttp.Send(
            HttpMethod.Post, $"{ExpensesPath(fundId, expenseId)}/{move}", accessToken,
            With(new Dictionary<string, object?> { ["rowVersion"] = await RowVersionAsync(accessToken, ExpensesPath(fundId, expenseId)) }, with));

    /// <summary>The expense entered by the first TenantAdmin and approved by the second.</summary>
    public static async Task<Guid> ApprovedExpenseAsync(FundWorld world, DateOnly from, object? with = null)
    {
        var id = await EnterExpenseAsync(world.Admin, world.FundId, from, with);
        var response = await MoveAsync(world.SecondAdmin, world.FundId, id, "approve");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        return id;
    }

    public static async Task<JsonElement> GetAsync(string accessToken, string path) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, accessToken), HttpStatusCode.OK);

    public static async Task<List<JsonElement>> ItemsAsync(string accessToken, string path) =>
        (await GetAsync(accessToken, path)).GetProperty("items").EnumerateArray().ToList();

    public static async Task<string> RowVersionAsync(string accessToken, string path) =>
        (await GetAsync(accessToken, path)).GetProperty("rowVersion").GetString()!;

    public static async Task<Guid> CreatedAsync(HttpResponseMessage response) =>
        (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private static string Path(Guid fundId, string rows, Guid? id) => $"{FundHttp.Path}/{fundId}/{rows}{(id is { } row ? $"/{row}" : "")}";

    private static Dictionary<string, object?> With(Dictionary<string, object?> body, object? with)
    {
        foreach (var property in with?.GetType().GetProperties() ?? [])
        {
            body[property.Name] = property.GetValue(with);
        }

        return body;
    }
}
