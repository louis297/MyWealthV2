using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Instruments;
using MyWealthV2.Application.FunctionalTests.MarketData;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R1, R4, R5, R8 and R9 (docs/features/fund-units.md): setting the units of a fund up, the unit
/// Instrument it makes, and who may do it.</summary>
[Parallelizable]
public class FundUnitSetupTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect_OnEveryRoute()
    {
        foreach (var (method, route, body) in Routes(Guid.NewGuid(), Guid.NewGuid()))
        {
            var response = await TenantHttp.Send(method, route, accessToken: null, body);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {route}");
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task ATenantAdminWrites_TheOfficerAndTheSystemAdminRead_AndNobodyElseDoes()
    {
        var world = await FundWorld.CreateAsync();
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        var settingsId = (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Single().GetProperty("id").GetGuid();

        foreach (var (method, route, body) in Routes(world.FundId, settingsId))
        {
            foreach (var token in new[] { world.Adviser, world.Customer })
            {
                (await TenantHttp.Send(method, route, token, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {route}");
            }

            foreach (var token in new[] { world.Officer, world.System })
            {
                (await TenantHttp.Send(method, route, token, body)).StatusCode.ShouldBe(
                    method == HttpMethod.Get ? HttpStatusCode.OK : HttpStatusCode.Forbidden, $"{method} {route}");
            }
        }
    }

    [Test]
    public async Task AFundOfAnotherTenant_Returns404_OnEveryRoute()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        var settingsId = (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Single().GetProperty("id").GetGuid();

        foreach (var (method, route, body) in Routes(world.FundId, settingsId))
        {
            (await TenantHttp.Send(method, route, other.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {route}");
        }

        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task SetUp_MakesTheUnitInstrument_WithTheNameAndTheCurrencyOfTheFund()
    {
        var world = await FundWorld.CreateAsync();
        var share = await MarketDataHttp.AddInstrumentAsync(world.Tenant.Id, "VTI", "USD");

        var response = await FundUnitHttp.PostAsync(world.Admin, world.FundId, new { symbol = " nbf " });

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"/instruments/{id}");
        var unit = await InstrumentAsync(world.Admin, id);
        (Text(unit, "symbol"), Text(unit, "name"), Text(unit, "quoteCurrency"), unit.GetProperty("isActive").GetBoolean())
            .ShouldBe(("NBF", "North Balanced Fund", "NZD", true));
        (unit.GetProperty("managedFundId").GetGuid(), Text(unit, "managedFundName")).ShouldBe((world.FundId, "North Balanced Fund"));
        unit.GetProperty("marketDataConnection").ValueKind.ShouldBe(JsonValueKind.Null);
        Text(unit, "issuerCountry").ShouldBe("NZ");
        var treatment = unit.GetProperty("fifTreatments").EnumerateArray().Single();
        (treatment.GetProperty("taxYear").GetInt32(), Text(treatment, "treatment"), Text(treatment, "note"))
            .ShouldBe((TaxYear.Of(DateTimeOffset.UtcNow), "NotForeign", null));
        unit.GetProperty("assetCategories").GetArrayLength().ShouldBe(0);

        var fund = await FundAsync(world.FundId);
        (fund.LaunchPrice, fund.PricedThrough).ShouldBe((1m, null));
        var listed = (await FundHttp.JsonAsync(await InstrumentHttp.Send(HttpMethod.Get, "/instruments", world.Admin), HttpStatusCode.OK))
            .GetProperty("items").EnumerateArray().ToDictionary(item => Text(item, "symbol")!);
        (listed["NBF"].GetProperty("managedFundId").GetGuid(), Text(listed["NBF"], "managedFundName"))
            .ShouldBe((world.FundId, "North Balanced Fund"));
        foreach (var other in new[] { listed["VTI"], await InstrumentAsync(world.Admin, share.PublicId) })
        {
            other.GetProperty("managedFundId").ValueKind.ShouldBe(JsonValueKind.Null);
            other.GetProperty("managedFundName").ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }

    [Test]
    public async Task SetUp_StoresTheFirstRowOfThePricingSettings_WithAStartingValueForEachMissingField()
    {
        var world = await FundWorld.CreateAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        await FundUnitHttp.SetUpAsync(world.Admin, second, new
        {
            symbol = "NGF",
            launchPrice = 10.25m,
            pricingWeekdays = new[] { "Thursday", "Tuesday" },
            priceDecimals = 2,
            unitDecimals = 6,
            priceMoveLimitPercent = 7.5m
        });

        var first = (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Single();
        first.GetProperty("effectiveFrom").ValueKind.ShouldBe(JsonValueKind.Null);
        Weekdays(first).ShouldBe(FundUnitHttp.MondayToFriday);
        Numbers(first).ShouldBe((4, 4, 5m));
        Text(first, "state").ShouldBe("InEffect");
        var stated = (await FundUnitHttp.SettingsAsync(world.Admin, second)).Single();
        Weekdays(stated).ShouldBe(["Tuesday", "Thursday"]);
        Numbers(stated).ShouldBe((2, 6, 7.5m));
        (await FundAsync(second)).LaunchPrice.ShouldBe(10.25m);
    }

    /// <summary>R33: a day whose fund valuation was stored before the fund had a unit is never priced.</summary>
    [Test]
    public async Task SetUp_OfAFundThatIsValuedAlready_IsPricedFromTheNextDay()
    {
        var world = await FundWorld.CreateAsync("NZD");
        var last = FundValuationDb.Last;
        await FundValuationDb.StartOnAsync(world.FundId, last.AddDays(-2));
        await FundValuationDb.AddAccountAsync(world.FundId, "NZD", last.AddDays(-2), 1_000m);
        await ValuationRunDb.RunAsync(world.Tenant.Id, last);

        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);

        var fund = await FundAsync(world.FundId);
        (fund.ValuedThrough, fund.PricedThrough).ShouldBe((last, last));
    }

    [TestCase("symbol", null, "Symbol", "Symbol must be 1 to 32 characters in [A-Z0-9.-].")]
    [TestCase("symbol", "NB F", "Symbol", "Symbol must be 1 to 32 characters in [A-Z0-9.-].")]
    [TestCase("symbol", "nbf.sim", "Symbol", "A symbol that ends in .SIM is priced by a market data connection.")]
    [TestCase("symbol", ".SIM", "Symbol", "A symbol that ends in .SIM is priced by a market data connection.")]
    [TestCase("symbol", "taken", "Symbol", "Symbol must be unique inside the tenant.")]
    [TestCase("launchPrice", null, "LaunchPrice", "LaunchPrice must be above 0 and at most 1,000,000, with at most 4 decimal places.")]
    [TestCase("launchPrice", 0, "LaunchPrice", "LaunchPrice must be above 0 and at most 1,000,000, with at most 4 decimal places.")]
    [TestCase("launchPrice", 1.00001, "LaunchPrice", "LaunchPrice must be above 0 and at most 1,000,000, with at most 4 decimal places.")]
    [TestCase("launchPrice", 1000000.01, "LaunchPrice", "LaunchPrice must be above 0 and at most 1,000,000, with at most 4 decimal places.")]
    [TestCase("pricingWeekdays", new string[0], "PricingWeekdays", "PricingWeekdays must name 1 to 7 different weekdays, Monday to Sunday.")]
    [TestCase("pricingWeekdays", new[] { "Monday", "monday" }, "PricingWeekdays", "PricingWeekdays must name 1 to 7 different weekdays, Monday to Sunday.")]
    [TestCase("pricingWeekdays", new[] { "1" }, "PricingWeekdays", "PricingWeekdays must name 1 to 7 different weekdays, Monday to Sunday.")]
    [TestCase("priceDecimals", 9, "PriceDecimals", "PriceDecimals must be a whole number from 0 to 8.")]
    [TestCase("priceDecimals", 2.5, "PriceDecimals", "PriceDecimals must be a whole number from 0 to 8.")]
    [TestCase("unitDecimals", -1, "UnitDecimals", "UnitDecimals must be a whole number from 0 to 8.")]
    [TestCase("priceMoveLimitPercent", 0, "PriceMoveLimitPercent", "PriceMoveLimitPercent must be above 0 and at most 100, with at most 2 decimal places.")]
    [TestCase("priceMoveLimitPercent", 5.005, "PriceMoveLimitPercent", "PriceMoveLimitPercent must be above 0 and at most 100, with at most 2 decimal places.")]
    public async Task SetUp_WithAFieldOutsideItsShape_Returns400AtTheField_AndWritesNothing(
        string field, object? value, string error, string message)
    {
        var world = await FundWorld.CreateAsync();
        await MarketDataHttp.AddInstrumentAsync(world.Tenant.Id, "TAKEN", "USD", active: false);
        var body = FundUnitHttp.Body(await FundHttp.RowVersionAsync(world.Admin, world.FundId));
        body[field] = value;

        var response = await TenantHttp.Send(HttpMethod.Post, FundUnitHttp.Path(world.FundId), world.Admin, body);

        await FundHttp.ShouldRefuseAsync(response, error, message);
        (await FundAsync(world.FundId)).LaunchPrice.ShouldBeNull();
        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).ShouldBeEmpty();
    }

    /// <summary>R4: the fund, its unit, the symbol, the settings, the launch price.</summary>
    [Test]
    public async Task SetUp_ChecksInTheOrderOfTheRule()
    {
        var world = await FundWorld.CreateAsync();
        var everythingWrong = new { symbol = "", priceDecimals = 9, unitDecimals = 9, launchPrice = 0m };

        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostAsync(world.Admin, world.FundId, everythingWrong), "Symbol", "Symbol must be 1 to 32 characters in [A-Z0-9.-].");
        var settings = await FundHttp.JsonAsync(
            await FundUnitHttp.PostAsync(world.Admin, world.FundId, new { priceDecimals = 9, unitDecimals = 9, launchPrice = 0m }),
            HttpStatusCode.BadRequest);
        settings.GetProperty("errors").EnumerateObject().Select(field => field.Name).ShouldBe(["PriceDecimals", "UnitDecimals"], ignoreOrder: true);

        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        await FundHttp.ShouldRefuseAsync(await FundUnitHttp.PostAsync(world.Admin, world.FundId, everythingWrong), "", "The fund already has a unit.");
        await FundHttp.ShouldRefuseAsync(await FundUnitHttp.PostAsync(world.Admin, world.FundId), "", "The fund already has a unit.");
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundHttp.ShouldRefuseAsync(await FundUnitHttp.PostAsync(world.Admin, world.FundId, everythingWrong), "", "The fund is closed.");
    }

    [Test]
    public async Task SetUp_NeedsTheCurrentRowVersion()
    {
        var world = await FundWorld.CreateAsync();

        var missing = await TenantHttp.Send(HttpMethod.Post, FundUnitHttp.Path(world.FundId), world.Admin, FundUnitHttp.Body(null));
        (await FundHttp.JsonAsync(missing, HttpStatusCode.BadRequest)).GetProperty("errors").TryGetProperty("RowVersion", out _).ShouldBeTrue();
        var stale = await TenantHttp.Send(
            HttpMethod.Post, FundUnitHttp.Path(world.FundId), world.Admin, FundUnitHttp.Body(Convert.ToBase64String(new byte[8])));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        (await FundAsync(world.FundId)).LaunchPrice.ShouldBeNull();
    }

    [Test]
    public async Task ARenameOfTheFund_RenamesItsUnit()
    {
        var world = await FundWorld.CreateAsync();
        var unitId = await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        var fund = await FundHttp.GetAsync(world.Admin, world.FundId);

        var response = await TenantHttp.Send(HttpMethod.Put, $"{FundHttp.Path}/{world.FundId}", world.Admin, new
        {
            name = "North Conservative Fund",
            startDate = Text(fund, "startDate"),
            rowVersion = Text(fund, "rowVersion")
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var unit = await InstrumentAsync(world.Admin, unitId);
        (Text(unit, "name"), Text(unit, "managedFundName"), Text(unit, "symbol")).ShouldBe(("North Conservative Fund", "North Conservative Fund", "NBF"));
    }

    private static IEnumerable<(HttpMethod Method, string Route, object? Body)> Routes(Guid fundId, Guid settingsId)
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var settings = FundUnitHttp.SettingsBody(tomorrow);
        yield return (HttpMethod.Post, FundUnitHttp.Path(fundId), FundUnitHttp.Body("AAAAAAAAB9E="));
        yield return (HttpMethod.Get, FundUnitHttp.SettingsPath(fundId), null);
        yield return (HttpMethod.Post, FundUnitHttp.SettingsPath(fundId), settings);
        yield return (HttpMethod.Get, FundUnitHttp.SettingsPath(fundId, settingsId), null);
        yield return (HttpMethod.Put, FundUnitHttp.SettingsPath(fundId, settingsId), FundUnitHttp.SettingsBody(tomorrow, new { rowVersion = "AAAAAAAAB9E=" }));
        yield return (HttpMethod.Delete, FundUnitHttp.SettingsPath(fundId, settingsId), null);
    }

    private static string? Text(JsonElement item, string field) => FundHttp.Text(item, field);

    private static List<string?> Weekdays(JsonElement settings) =>
        settings.GetProperty("pricingWeekdays").EnumerateArray().Select(day => day.GetString()).ToList();

    private static (int, int, decimal) Numbers(JsonElement settings) => (
        settings.GetProperty("priceDecimals").GetInt32(), settings.GetProperty("unitDecimals").GetInt32(),
        settings.GetProperty("priceMoveLimitPercent").GetDecimal());

    private static async Task<JsonElement> InstrumentAsync(string token, Guid id) =>
        await FundHttp.JsonAsync(await InstrumentHttp.Send(HttpMethod.Get, $"/instruments/{id}", token), HttpStatusCode.OK);

    private static async Task<ManagedFund> FundAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == fundId);
    }
}
