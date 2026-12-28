using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUpdateHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUpdateWorld;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-update R1, R9 to R15 and R44 (docs/features/fund-update.md): the return of a fund, with the figures of §1.1 28 years
/// early.</summary>
[Parallelizable]
public class FundReturnRouteTests : TestBase
{
    private const string PastYear = "?from=1999-04-01&to=2000-03-31";

    /// <summary>R44: the whole body of §8.1, by everybody who may read it.</summary>
    [Test]
    public async Task ThePastYearOfTheExample_IsReadByEachRole()
    {
        var world = await FundUpdateWorld.CreateAsync();

        foreach (var token in new[] { world.Admin, world.Fund.Officer, world.Fund.System })
        {
            var item = await ReadAsync(token, ReturnsPath(world.FundId, PastYear));

            Fields(item).ShouldBe(
            [
                "managedFundId", "currency", "status", "from", "to", "dayCount", "firstPriceDay", "dealtThrough", "opening", "closing", "beforeTax",
                "afterTax", "pricingErrors"
            ]);
            item.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
            new[] { "currency", "status", "from", "to", "firstPriceDay", "dealtThrough" }.Select(field => FundHttp.Text(item, field))
                .ShouldBe(["NZD", "Ok", "1999-04-01", "2000-03-31", "1999-02-01", "2000-03-31"]);
            Number(item, "dayCount").ShouldBe(366);
            ShouldBePrice(item.GetProperty("opening"), OpeningDay, 1.0150m);
            ShouldBePrice(item.GetProperty("closing"), QuarterEnd, 1.0485m);
            Figures(item.GetProperty("beforeTax")).ShouldBe((3.3005m, null));
            var afterTax = item.GetProperty("afterTax");
            Fields(afterTax).ShouldBe(["status", "returnPercent", "annualisedPercent", "taxFrom", "incompleteDays", "unitsAtEnd", "accruedTax"]);
            Figures(afterTax).ShouldBe((3.1790m, null));
            (FundHttp.Text(afterTax, "status"), FundHttp.Text(afterTax, "taxFrom"), Number(afterTax, "incompleteDays")).ShouldBe(("Ok", "1999-12-29", 0));
            (Number(afterTax, "unitsAtEnd"), Number(afterTax, "accruedTax")).ShouldBe((0.999586372361m, 0.000799680680m));
            item.GetProperty("pricingErrors").GetArrayLength().ShouldBe(0);
        }
    }

    /// <summary>R9: with no period, from the first price day to the last day the fund is dealt for. R11: 424 days are a return a year too.
    /// </summary>
    [Test]
    public async Task WithNoPeriod_TheReturnIsSinceTheFundStarted()
    {
        var world = await FundUpdateWorld.CreateAsync();

        foreach (var query in new[] { "", "?from=1999-02-01", "?from=1990-01-01", "?to=2000-03-31" })
        {
            var item = await ReadAsync(world.Admin, ReturnsPath(world.FundId, query));

            (FundHttp.Text(item, "from"), FundHttp.Text(item, "to"), Number(item, "dayCount")).ShouldBe(("1999-02-02", "2000-03-31", 424));
            Figures(item.GetProperty("beforeTax")).ShouldBe((4.8500m, 4.1613m));
            Figures(item.GetProperty("afterTax")).ShouldBe((4.7267m, 4.0558m));
        }
    }

    [Test]
    public async Task APeriodThatCannotBeRead_IsRefused()
    {
        var world = await FundUpdateWorld.CreateAsync();

        foreach (var (query, field, message) in new[]
                 {
                     ("?from=1999-13-01", "From", "From must be a date as yyyy-MM-dd."),
                     ("?to=soon", "To", "To must be a date as yyyy-MM-dd."),
                     ("?from=2000-02-01&to=2000-01-31", "From", "From must not be after To."),
                     ("?from=2000-04-01", "From", "From must not be after To."),
                     ("?to=2000-04-01", "To", "A return can be read only up to the last day the fund is dealt for."),
                     ("?to=1999-02-01", "To", "A return can be read only to a day after the first price day of the fund."),
                     ("?to=1999-01-31", "To", "A return can be read only to a day after the first price day of the fund.")
                 })
        {
            await FundHttp.ShouldRefuseAsync(await GetAsync(world.Admin, ReturnsPath(world.FundId, query)), field, message);
        }
    }

    /// <summary>R44: 3,660 days are read and 3,661 are not. The fund is moved back eleven years for it.</summary>
    [Test]
    public async Task APeriodOfMoreThan3660Days_IsRefused()
    {
        var world = await FundUpdateWorld.CreateAsync();
        await world.AddDaysAsync(new DateOnly(1989, 1, 2), new DateOnly(1989, 1, 2));
        await world.AddPricesAsync((new DateOnly(1989, 1, 2), 0.9000m));

        var first = QuarterEnd.AddDays(-3_659);
        Number(await ReadAsync(world.Admin, ReturnsPath(world.FundId, $"?from={Text(first)}")), "dayCount").ShouldBe(3_660);
        await FundHttp.ShouldRefuseAsync(
            await GetAsync(world.Admin, ReturnsPath(world.FundId, $"?from={Text(first.AddDays(-1))}")), "From", "A period covers at most 3,660 days.");
        await FundHttp.ShouldRefuseAsync(await GetAsync(world.Admin, ReturnsPath(world.FundId)), "From", "A period covers at most 3,660 days.");
    }

    /// <summary>R44: a fund that has no return yet says so, and is no error.</summary>
    [Test]
    public async Task AFundWithNoReturnYet_AnswersNoPrice()
    {
        var fund = await FundWorld.CreateAsync("NZD");
        var item = await ReadAsync(fund.Admin, ReturnsPath(fund.FundId, "?from=1999-04-01"));
        ShouldHaveNoFigure(item);
        FundHttp.Text(item, "firstPriceDay").ShouldBeNull();

        var world = await FundUpdateWorld.CreateAsync("South Advisory", "south-advisory");
        await world.SetThroughAsync(QuarterEnd, dealt: Launch);
        item = await ReadAsync(world.Admin, ReturnsPath(world.FundId));
        ShouldHaveNoFigure(item);
        (FundHttp.Text(item, "firstPriceDay"), FundHttp.Text(item, "dealtThrough")).ShouldBe(("1999-02-01", "1999-02-01"));
    }

    /// <summary>R13: the first reason that applies, and no figure.</summary>
    [Test]
    public async Task AReturnAfterTaxWithNoFigure_SaysWhy()
    {
        var world = await FundUpdateWorld.CreateAsync();

        var before = await ReadAsync(world.Admin, ReturnsPath(world.FundId, "?to=1999-12-28"));
        ShouldHaveNoTax(before, "NoTaxSettings");
        Figures(before.GetProperty("beforeTax")).Return.ShouldNotBeNull();

        await world.SetThroughAsync(QuarterEnd, attributed: QuarterEnd.AddDays(-1));
        ShouldHaveNoTax(await ReadAsync(world.Admin, ReturnsPath(world.FundId, PastYear)), "NotAttributed");
    }

    /// <summary>R14: an error of the opening day is listed once the firm decided it, and changes no figure.</summary>
    [Test]
    public async Task APricingErrorOfTheOpeningDay_IsListed_AndChangesNoFigure()
    {
        var world = await FundUpdateWorld.CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, Body(null, (OpeningDay, 804_000m)));
        (await ReadAsync(world.Admin, ReturnsPath(world.FundId, PastYear))).GetProperty("pricingErrors").GetArrayLength().ShouldBe(0);

        await DecideAsync(world.Fund, id);

        var item = await ReadAsync(world.Admin, ReturnsPath(world.FundId, PastYear));
        var error = item.GetProperty("pricingErrors").EnumerateArray().ShouldHaveSingleItem();
        Fields(error).ShouldBe(["date", "publishedPrice", "correctPrice", "errorPercent", "status"]);
        (FundHttp.Text(error, "date"), Number(error, "publishedPrice"), Number(error, "correctPrice"), FundHttp.Text(error, "status"))
            .ShouldBe(("1999-03-31", 1.0150m, 1.0050m, "Approved"));
        Number(error, "errorPercent").ShouldBe(1.00m);
        (Figures(item.GetProperty("beforeTax")).Return, Figures(item.GetProperty("afterTax")).Return).ShouldBe((3.3005m, 3.1790m));
        (await ReadAsync(world.Admin, ReturnsPath(world.FundId, "?from=1999-07-01"))).GetProperty("pricingErrors").GetArrayLength().ShouldBe(0);
    }

    /// <summary>R15: quarter 4 is applied after the period, so the read accrued it and it stays accrued.</summary>
    [Test]
    public async Task AReadAfterTheNextQuarterIsApplied_IsTheSame()
    {
        var world = await FundUpdateWorld.CreateAsync();
        var first = await ReadAsync(world.Admin, ReturnsPath(world.FundId, PastYear));

        await world.AddDaysAsync(QuarterEnd.AddDays(1), MondayOfApril);
        await world.AddPricesAsync((MondayOfApril, 1.0500m));
        await world.AddAppliedQuarterAsync(4, new DateOnly(2000, 1, 1), QuarterEnd, MondayOfApril, 1.0500m);
        await world.SetThroughAsync(MondayOfApril);

        var second = await ReadAsync(world.Admin, ReturnsPath(world.FundId, PastYear));
        foreach (var part in new[] { "opening", "closing", "beforeTax", "afterTax", "pricingErrors" })
        {
            second.GetProperty(part).GetRawText().ShouldBe(first.GetProperty(part).GetRawText());
        }

        Number((await ReadAsync(world.Admin, ReturnsPath(world.FundId, "?from=1999-04-01"))).GetProperty("afterTax"), "accruedTax").ShouldBe(0m);
    }

    /// <summary>R1: 401 without a token, 403 for an Adviser and a Customer, 404 for another Tenant and for an unknown fund.</summary>
    [Test]
    public async Task OthersCannotReadIt()
    {
        var world = await FundUpdateWorld.CreateAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        var path = ReturnsPath(world.FundId);

        (await GetAsync(null, path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await GetAsync(world.Fund.Adviser, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetAsync(world.Fund.Customer, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetAsync(south.Admin, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(world.Admin, ReturnsPath(Guid.NewGuid()))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static void ShouldBePrice(JsonElement item, DateOnly date, decimal price)
    {
        Fields(item).ShouldBe(["date", "price"]);
        (FundHttp.Text(item, "date"), Number(item, "price")).ShouldBe((Text(date), price));
    }

    private static (decimal? Return, decimal? Annualised) Figures(JsonElement item) => (Number(item, "returnPercent"), Number(item, "annualisedPercent"));

    private static void ShouldHaveNoFigure(JsonElement item)
    {
        FundHttp.Text(item, "status").ShouldBe("NoPrice");
        foreach (var field in new[] { "from", "to", "dayCount", "opening", "closing", "beforeTax", "afterTax" })
        {
            item.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }
    }

    private static void ShouldHaveNoTax(JsonElement item, string status)
    {
        var afterTax = item.GetProperty("afterTax");
        FundHttp.Text(afterTax, "status").ShouldBe(status);
        new[] { "returnPercent", "annualisedPercent", "unitsAtEnd", "accruedTax" }.ShouldAllBe(field => Number(afterTax, field) == null);
        FundHttp.Text(afterTax, "taxFrom").ShouldBeNull();
    }
}
