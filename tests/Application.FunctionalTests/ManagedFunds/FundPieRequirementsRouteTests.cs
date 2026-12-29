using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundLimitHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// Fund-limits R20 to R23, R33 (docs/features/fund-limits.md): the quarter ends of a PIE by their route, on §1.1. No run of a test values
/// a year of days, so the checks of the quarter ends are stored through the Domain with the figures of the example, six years early:
/// the fund is a multi-rate PIE from 2021-12-29.
/// </summary>
[Parallelizable]
public class FundPieRequirementsRouteTests : TestBase
{
    private static readonly DateOnly From = new(2021, 12, 29);
    private static readonly DateOnly December = new(2021, 12, 31);
    private static readonly DateOnly March = new(2022, 3, 31);
    private static readonly DateOnly June = new(2022, 6, 30);
    private static readonly DateOnly September = new(2022, 9, 30);
    private static readonly DateOnly NextDecember = new(2022, 12, 31);

    private static string PiePath(Guid fundId, string query = "") => $"{FundHttp.Path}/{fundId}/pie-requirements{query}";

    private static decimal[] Few() => [400_000m, 200_000m, 120_000m, 80_000m];

    /// <summary>22 investors, A with <paramref name="largest"/> of <paramref name="onIssue"/>.</summary>
    private static decimal[] TwentyTwo(decimal largest, decimal onIssue) => [largest, .. Enumerable.Repeat((onIssue - largest) / 21m, 21)];

    /// <summary>A fund that is a multi-rate PIE, with a check of each quarter end that has the investors given.</summary>
    private static async Task<FundWorld> CreateAsync(params (DateOnly Day, decimal[] Units)[] ends)
    {
        var world = await FundWorld.CreateAsync();
        await FundValuationDb.StartOnAsync(world.FundId, From);
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        await FundIncomeDb.StateAsync(world.FundId, From);
        await FundIncomeDb.InDbAsync(async db =>
        {
            var fund = await db.ManagedFunds.IgnoreQueryFilters().SingleAsync(row => row.PublicId == world.FundId);
            var run = MyWealthV2.Domain.Entities.ValuationRun.Start(fund.TenantId, ends[^1].Day, MyWealthV2.Domain.Enums.ValuationRunTrigger.Scheduled, null, DateTimeOffset.UtcNow);
            run.CreatedBy = "test";
            db.ValuationRuns.Add(run);
            await db.SaveChangesAsync();
            var open = new List<FundLimitBreach>();
            foreach (var (day, units) in ends)
            {
                var accounts = Enumerable.Range(1, units.Length).ToDictionary(account => account, account => account);
                var investors = FundInvestorCount.Of(accounts.Keys.ToDictionary(account => account, account => units[account - 1]), accounts);
                var check = FundLimitCheck.Of(fund, FundValuation.From(fund, day, [], run.Id, FundValuationDb.At(day)), null, null, investors, true, run.Id, DateTimeOffset.UtcNow);
                var changes = FundLimitBreach.Follow(check, open, 1m, DateTimeOffset.UtcNow);
                open.AddRange(changes.Opened);
                open.RemoveAll(changes.Ended.Contains);
                db.FundLimitChecks.Add(check);
                db.FundLimitBreaches.AddRange(changes.Opened);
                await db.SaveChangesAsync();
            }

            return await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.Id == fund.Id)
                .ExecuteUpdateAsync(row => row.SetProperty(item => item.LimitsCheckedThrough, ends[^1].Day));
        });
        return world;
    }

    private static (string?, string?)[] States(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(row => (FundHttp.Text(row, "quarterEnd"), FundHttp.Text(row, "state")))];

    /// <summary>§1.1: the five quarter ends, the latest first, and what the item of the fund says.</summary>
    [Test]
    public async Task TheQuarterEndsOfTheExample()
    {
        var world = await CreateAsync(
            (December, Few()), (March, Few()), (June, Few()), (September, TwentyTwo(396_000m, 1_850_000m)), (NextDecember, TwentyTwo(350_000m, 1_804_000m)));
        var largest = (await FundLimitDb.BreachesAsync(world.FundId)).Single(row => row.Kind == FundLimitKind.MaximumInvestorInterest).PublicId;

        var list = await ReadAsync(world.Officer, PiePath(world.FundId));

        (Number(list, "page"), Number(list, "pageSize"), Number(list, "totalCount")).ShouldBe((1, 20, 5));
        States(list).ShouldBe(
        [
            (Text(NextDecember), "Met"), (Text(September), "FirstQuarter"), (Text(June), "Disregarded"), (Text(March), "Disregarded"), (Text(December), "Disregarded")
        ]);
        list.GetProperty("items")[1].GetRawText().ShouldBe(
            $$"""{"quarterEnd":"2022-09-30","quarterStart":"2022-07-01","disregarded":false,"state":"FirstQuarter","requirements":[{"kind":"MinimumInvestors","breachId":null,"title":null,"status":"Inside","measured":22,"min":20,"max":null,"outcome":null,"state":"Met","remedyBy":null},{"kind":"MaximumInvestorInterest","breachId":"{{largest}}","title":null,"status":"Outside","measured":21.4054,"min":null,"max":20,"outcome":null,"state":"FirstQuarter","remedyBy":"2022-12-31"}]}""");
        (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("pieRequirements").GetRawText()
            .ShouldBe("""{"quarterEnd":"2022-12-31","state":"Met"}""");
        States(await ReadAsync(world.Admin, PiePath(world.FundId, "?pageSize=2&page=2"))).ShouldBe([(Text(June), "Disregarded"), (Text(March), "Disregarded")]);
    }

    /// <summary>R22, R23: a failure on two quarter ends in a row changes no tax settings, and the read gives what the firm says now.</summary>
    [Test]
    public async Task AFailureThatIsNotRemedied_ChangesNothing_AndAnExceptionTurnsIt()
    {
        var world = await CreateAsync((June, Few()), (September, TwentyTwo(396_000m, 1_850_000m)), (NextDecember, TwentyTwo(396_000m, 1_850_000m)));
        var settings = await ReadAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId));
        States(await ReadAsync(world.Admin, PiePath(world.FundId))).Take(2).ShouldBe([(Text(NextDecember), "NotRemedied"), (Text(September), "FirstQuarter")]);
        (await ReadAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId))).GetRawText().ShouldBe(settings.GetRawText());
        var largest = (await FundLimitDb.BreachesAsync(world.FundId)).Single(row => row.Kind == FundLimitKind.MaximumInvestorInterest).PublicId;

        await AssessAsync(world.Admin, world.FundId, largest, NextDecember, new { outcome = "ExceptionApplies" });

        var list = await ReadAsync(world.Admin, PiePath(world.FundId));
        States(list).Take(2).ShouldBe([(Text(NextDecember), "Excepted"), (Text(September), "Excepted")]);
        FundHttp.Text(list.GetProperty("items")[0].GetProperty("requirements")[1], "outcome").ShouldBe("ExceptionApplies");
    }

    /// <summary>R21: a recorded breach of a requirement of a PIE is a requirement too.</summary>
    [Test]
    public async Task ARecordedBreach_IsARequirement()
    {
        var world = await CreateAsync((September, [.. Enumerable.Repeat(100m, 25)]));
        var id = await RecordAsync(world.Admin, world.FundId, September.AddDays(-3));
        await RecordAsync(world.Admin, world.FundId, September.AddDays(-3), new { group = "InvestmentPolicy" });

        var last = (await ReadAsync(world.Admin, PiePath(world.FundId))).GetProperty("items")[0];

        FundHttp.Text(last, "state").ShouldBe("FirstQuarter");
        last.GetProperty("requirements").GetArrayLength().ShouldBe(3);
        last.GetProperty("requirements")[2].GetRawText().ShouldBe(
            $$"""{"kind":null,"breachId":"{{id}}","title":"Shareholding in KORU Limited above 20%","status":null,"measured":null,"min":null,"max":null,"outcome":null,"state":"FirstQuarter","remedyBy":"2022-12-31"}""");
    }

    [Test]
    public async Task AFundThatIsNoPie_HasNone()
    {
        var world = await FundWorld.CreateAsync();
        await ShouldHaveNoneAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, FundChargeHttp.Today.AddDays(50));
        await ShouldHaveNoneAsync();

        async Task ShouldHaveNoneAsync()
        {
            Number(await ReadAsync(world.Admin, PiePath(world.FundId)), "totalCount").ShouldBe(0);
            (await FundHttp.GetAsync(world.Admin, world.FundId)).GetProperty("pieRequirements").ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }

    [Test]
    public async Task WhoMayRead()
    {
        var world = await FundWorld.CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");
        foreach (var (token, status) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized), (world.Admin, HttpStatusCode.OK), (world.Officer, HttpStatusCode.OK), (world.System, HttpStatusCode.OK),
                     (world.Adviser, HttpStatusCode.Forbidden), (world.Customer, HttpStatusCode.Forbidden), (south.Admin, HttpStatusCode.NotFound)
                 })
        {
            (await GetAsync(token, PiePath(world.FundId))).StatusCode.ShouldBe(status);
        }

        (await GetAsync(world.Admin, PiePath(world.FundId, "?pageSize=101"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await GetAsync(world.Admin, PiePath(world.FundId, $"?tenantId={world.Tenant.PublicId}"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
