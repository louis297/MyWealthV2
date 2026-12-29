using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// Fund-limits R25 (docs/features/fund-limits.md): what the last day as a multi-rate PIE ends, in the fund tax world. The last PIE day is
/// Thursday 2021-12-30, one day before the end of its quarter; no route writes a day of the past, so the database gets it.
/// </summary>
[Parallelizable]
public class FundLastPieDayTests : TestBase
{
    private static Task EndAsync(Guid fundId, DateOnly day) => FundIncomeDb.InDbAsync(db => db.FundTaxSettings.IgnoreQueryFilters()
        .Where(row => db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == fundId))
        .ExecuteUpdateAsync(row => row.SetProperty(item => item.MultiRatePieTo, day)
            .SetProperty(item => item.LastDayStatedByUserId, item => item.StatedByUserId)
            .SetProperty(item => item.LastDayStatedByName, "Tess Admin").SetProperty(item => item.LastDayStatedAt, FundValuationDb.At(day))));

    /// <summary>The world with the income of the two days, 5,000.00 and -800.00, and the last PIE day on the second.</summary>
    private static async Task<FundTaxWorld> CreateAsync()
    {
        var world = await LaunchAsync();
        await world.RunAsync(Thursday);
        await FundIncomeDb.StateAsync(world.FundId, Wednesday);
        await FundTaxDb.AddIncomesAsync(world.FundId, (Wednesday, 5_000.00m, 350.00m, 0m, true), (Thursday, -800.00m, 0m, 0m, true));
        await EndAsync(world.FundId, Thursday);
        return world;
    }

    [Test]
    public async Task TheIncomeAndTheAttribution_StopOnTheDay_AndTheLastQuarterEndsOnIt()
    {
        var world = await CreateAsync();

        var run = await world.RunAsync(Sunday);

        (run.FundsFailed, run.FundAttributionDays, run.FundTaxQuartersWorkedOut).ShouldBe((0, 2, 1));
        var fund = await FundIncomeDb.InDbAsync(db => db.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == world.FundId));
        (fund.ValuedThrough, fund.PricedThrough, fund.IncomeThrough, fund.AttributedThrough).ShouldBe((Sunday, Sunday, Thursday, Thursday));
        (await world.AttributionsAsync()).Select(row => row.Date).ShouldBe([Wednesday, Thursday], ignoreOrder: true);
        var quarter = (await world.QuartersAsync()).ShouldHaveSingleItem();
        (quarter.TaxYear, quarter.Quarter, quarter.From, quarter.To, quarter.Status, quarter.AttributedAmount)
            .ShouldBe((2022, 3, Wednesday, Thursday, FundTaxQuarterStatus.Ready, 4_200m));

        var settings = await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId));
        (settings.GetProperty("ended").GetBoolean(), settings.GetProperty("waitingFor").ValueKind).ShouldBe((true, JsonValueKind.Null));
    }

    /// <summary>The last quarter is applied on the next pricing day, no quarter follows it, and the tax year of the fund is final with
    /// it.</summary>
    [Test]
    public async Task TheLastQuarter_IsApplied_AndTheTaxYearIsFinal()
    {
        var world = await CreateAsync();
        await FundTaxDb.SetFundIrdNumberAsync(world.FundId, "49091850");
        await world.RunAsync(Sunday);
        var file = new { kind = "AnnualReconciliation", taxYear = 2022 };
        await FundHttp.ShouldRefuseAsync(await MakeFileAsync(), "", "The tax of this fund for tax year 2022 is not applied through 30 December 2021 yet.");
        (await FundChargeHttp.GetAsync(world.Admin, FundTaxHttp.YearsPath(world.FundId, "/2022"))).GetProperty("final").GetBoolean().ShouldBeFalse();

        var run = await world.RunAsync(Monday.AddDays(1));

        run.FundsFailed.ShouldBe(0);
        var quarter = (await world.QuartersAsync()).ShouldHaveSingleItem();
        (quarter.Status, quarter.To, quarter.AppliedDay).ShouldBe((FundTaxQuarterStatus.Applied, Thursday, Monday));
        var year = await FundChargeHttp.GetAsync(world.Admin, FundTaxHttp.YearsPath(world.FundId, "/2022"));
        (year.GetProperty("final").GetBoolean(), FundHttp.Text(year, "through")).ShouldBe((true, "2021-12-30"));
        var summary = FundTaxHttp.Items(await FundChargeHttp.GetAsync(world.Admin, $"/accounts/{world.A.AccountId}/fund-tax-summaries")).ShouldHaveSingleItem();
        summary.GetProperty("final").GetBoolean().ShouldBeTrue();
        (await MakeFileAsync()).StatusCode.ShouldBe(HttpStatusCode.OK);

        Task<HttpResponseMessage> MakeFileAsync() =>
            TenantHttp.Send(HttpMethod.Post, $"{FundHttp.Path}/{world.FundId}/inland-revenue-files", world.Admin, file);
    }

    /// <summary>The checks of the days after it have no investor line, and the breaches of the requirements end as limits that are no
    /// more.</summary>
    [Test]
    public async Task TheBreachesOfThePieRequirements_End()
    {
        var world = await LaunchAsync();
        await FundIncomeDb.StateAsync(world.FundId, Wednesday);
        await EndAsync(world.FundId, Thursday);

        await world.RunAsync(Sunday);

        var breaches = await FundLimitDb.BreachesAsync(world.FundId);
        breaches.Select(row => (row.Kind, row.FirstDay, row.LastDay, row.EndReason)).ShouldBe(
        [
            (FundLimitKind.MinimumInvestors, Wednesday, Thursday, LimitBreachEndReason.LimitRemoved),
            (FundLimitKind.MaximumInvestorInterest, Wednesday, Thursday, LimitBreachEndReason.LimitRemoved)
        ], ignoreOrder: true);
        (await FundLimitDb.ChecksAsync(world.FundId)).OrderBy(row => row.Date).Select(row => (row.Date, row.Lines.Count))
            .ShouldBe([(Tuesday, 0), (Wednesday, 2), (Thursday, 2), (Friday, 0), (Saturday, 0), (Sunday, 0)]);
    }

    /// <summary>The figures of a quarter end after the day wait for no income after it, and say so.</summary>
    [Test]
    public async Task TheFiguresOfAQuarterEndAfterTheDay_AreReady()
    {
        var world = await FundUpdateWorld.WithFiguresAsync();
        var last = new DateOnly(2000, 3, 29);
        await EndAsync(world.FundId, last);
        await FundIncomeDb.InDbAsync(db => db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == world.FundId)
            .ExecuteUpdateAsync(row => row.SetProperty(item => item.IncomeThrough, last).SetProperty(item => item.AttributedThrough, last)));

        var item = await FundChargeHttp.GetAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/fund-updates/2000-03-31");

        item.GetProperty("ready").GetBoolean().ShouldBeTrue();
        item.GetProperty("returns").GetProperty("pastYear").GetProperty("afterTaxPercent").GetDecimal().ShouldBe(3.18m);
        item.GetProperty("notes").EnumerateArray().Select(note => note.GetString()).Take(4)
            .ShouldBe(["ReturnsFromUnitPrices", "NoMarketIndex", "TaxFrom", "TaxTo"]);
    }
}
