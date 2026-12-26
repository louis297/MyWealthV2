using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Applications and redemptions, and the funds that can be dealt in, by their routes (docs/features/fund-dealing.md
/// §8).</summary>
internal static class DealingHttp
{
    public const string Path = "/dealing-instructions";

    public const string FundsPath = "/dealing-funds";

    public const string StaleRowVersion = "AAAAAAAAAAE=";

    public static Dictionary<string, object?> Application(Guid fundId, Guid accountId, decimal amount) => new()
    {
        ["kind"] = "Application",
        ["managedFundId"] = fundId,
        ["accountId"] = accountId,
        ["amount"] = amount
    };

    /// <summary>A redemption of the form <c>Units</c>, <c>Amount</c> or <c>All</c>; <paramref name="requested"/> goes into the
    /// field of the first two.</summary>
    public static Dictionary<string, object?> Redemption(Guid fundId, Guid accountId, string form, decimal? requested = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["kind"] = "Redemption",
            ["managedFundId"] = fundId,
            ["accountId"] = accountId,
            ["form"] = form
        };
        if (requested is not null)
        {
            body[form == "Units" ? "units" : "amount"] = requested;
        }

        return body;
    }

    public static Task<HttpResponseMessage> PostAsync(string? accessToken, Dictionary<string, object?> body, Guid? key = null) =>
        TransactionHttp.Send(HttpMethod.Post, Path, accessToken, body, key ?? Guid.NewGuid());

    /// <summary>Enters an instruction and answers its id.</summary>
    public static async Task<Guid> EnterAsync(string accessToken, Dictionary<string, object?> body, Guid? key = null) =>
        (await FundHttp.JsonAsync(await PostAsync(accessToken, body, key), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    public static async Task<JsonElement> GetAsync(string accessToken, Guid id) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, $"{Path}/{id}", accessToken), HttpStatusCode.OK);

    public static async Task<JsonElement> ListAsync(string accessToken, string query = "") =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, Path + query, accessToken), HttpStatusCode.OK);

    public static async Task<List<Guid>> IdsAsync(string accessToken, string query = "") =>
        (await ListAsync(accessToken, query)).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    /// <summary>Posts a cancel with the current <c>rowVersion</c> of the instruction.</summary>
    public static async Task<HttpResponseMessage> CancelAsync(string accessToken, Guid id) =>
        await TenantHttp.Send(
            HttpMethod.Post, $"{Path}/{id}/cancel", accessToken, new { rowVersion = Convert.ToBase64String((await FindAsync(id)).RowVersion) });

    public static async Task<List<JsonElement>> FundsAsync(string accessToken, string query = "") =>
        (await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, FundsPath + query, accessToken), HttpStatusCode.OK))
        .GetProperty("items").EnumerateArray().ToList();

    /// <summary>The reads and the two writes.</summary>
    public static IEnumerable<(HttpMethod Method, string Route, object? Body)> Routes(Guid fundId, Guid accountId, Guid id)
    {
        yield return (HttpMethod.Get, Path, null);
        yield return (HttpMethod.Get, $"{Path}/{id}", null);
        yield return (HttpMethod.Get, FundsPath, null);
        yield return (HttpMethod.Post, Path, Application(fundId, accountId, 1m));
        yield return (HttpMethod.Post, $"{Path}/{id}/cancel", new { rowVersion = StaleRowVersion });
    }

    /// <summary>The instruction as the database has it.</summary>
    public static async Task<DealingInstruction> FindAsync(Guid id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DealingInstructions
            .IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == id);
    }

    public static async Task<int> CountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DealingInstructions.IgnoreQueryFilters().CountAsync();
    }

    /// <summary>Moves the cut-off of an instruction into the past, as time does.</summary>
    public static async Task PassCutOffAsync(Guid id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var past = DateTimeOffset.UtcNow.AddMinutes(-1);
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [DealingInstructions] SET [CutOffAt] = {past} WHERE [PublicId] = {id}");
    }

    /// <summary>The pricing day and the cut-off of an instruction entered at <paramref name="at"/> in a fund with the starting
    /// settings: Monday to Friday, 02:00 UTC.</summary>
    public static (DateOnly Day, DateTimeOffset CutOffAt) NextPricingDay(DateTimeOffset at)
    {
        var day = DateOnly.FromDateTime(at.UtcDateTime);
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || FundValuationDb.At(day) <= at)
        {
            day = day.AddDays(1);
        }

        return (day, FundValuationDb.At(day));
    }
}

/// <summary>The dealing test world (docs/features/fund-dealing.md §10): the fund units world after its launch. Ned holds
/// 1,000,000 <c>NBF</c> on one Custodial account in NZD and has 5,000.00 NZD on another.</summary>
internal sealed record DealingWorld(FundUnitWorld Units, Guid HolderId, Guid CashId)
{
    public FundWorld Fund => Units.Fund;

    public Guid FundId => Units.FundId;

    public string Admin => Units.Admin;

    public string Adviser => Fund.Adviser;

    public string Customer => Fund.Customer;

    public static async Task<DealingWorld> CreateAsync(
        object? settings = null, string name = "North Advisory", string code = "north-advisory", decimal cash = 5_000m)
    {
        var units = await FundUnitWorld.CreateAsync(settings: settings, name: name, code: code);
        var holder = await units.LaunchAsync();
        var payer = await units.OpenHolderAsync("Cash");
        if (cash > 0m)
        {
            await FundAccountHttp.AddCashAsync(payer, cash);
        }

        return new DealingWorld(units, holder, payer);
    }

    public Dictionary<string, object?> Application(decimal amount, Guid? accountId = null) =>
        DealingHttp.Application(FundId, accountId ?? CashId, amount);

    public Dictionary<string, object?> Redemption(string form, decimal? requested = null, Guid? accountId = null) =>
        DealingHttp.Redemption(FundId, accountId ?? HolderId, form, requested);

    /// <summary>What the account item reserves: its cash, and the units of each fund.</summary>
    public async Task<(decimal Cash, List<(string Symbol, decimal Units)> Units)> ReservedAsync(Guid accountId)
    {
        var item = await FundAccountHttp.ItemAsync(Admin, accountId);
        return (
            item.GetProperty("reservedCash").GetDecimal(),
            item.GetProperty("reservedUnits").EnumerateArray()
                .Select(row => (row.GetProperty("symbol").GetString()!, row.GetProperty("units").GetDecimal())).ToList());
    }
}
