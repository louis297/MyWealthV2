using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R9 to R11 and R46 (docs/features/fund-units.md): the rows of the pricing settings of a fund, by their
/// routes. <see cref="FundUnitSetupTests"/> has who may call them.</summary>
[Parallelizable]
public class UnitPricingSettingsRouteTests : TestBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static async Task<FundWorld> CreateAsync()
    {
        var world = await FundWorld.CreateAsync();
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        return world;
    }

    [Test]
    public async Task ARowIsAdded_AndTheListHasTheFirstRowFirst_ThenEachByItsFirstDay()
    {
        var world = await CreateAsync();
        var later = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(60));

        var response = await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1), new
        {
            pricingWeekdays = new[] { "Sunday", "Wednesday" },
            priceDecimals = 6,
            unitDecimals = 2,
            priceMoveLimitPercent = 2.25m
        });

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe(FundUnitHttp.SettingsPath(world.FundId, id));
        var rows = await FundUnitHttp.SettingsAsync(world.Admin, world.FundId);
        rows.Select(row => (FundHttp.Text(row, "effectiveFrom"), FundHttp.Text(row, "state"))).ShouldBe(
            [(null, "InEffect"), (Day(1), "Pending"), (Day(60), "Pending")]);
        rows[2].GetProperty("id").GetGuid().ShouldBe(later);
        var item = await ItemAsync(world, id);
        item.EnumerateObject().Select(field => field.Name).ShouldBe(
        [
            "id", "effectiveFrom", "pricingWeekdays", "priceDecimals", "unitDecimals", "priceMoveLimitPercent", "cutOffTime",
            "minimumApplicationAmount", "minimumHoldingUnits", "pricingErrorThresholdPercent", "minimumCompensationAmount", "state", "rowVersion"
        ]);
        item.GetProperty("pricingWeekdays").EnumerateArray().Select(day => day.GetString()).ShouldBe(["Wednesday", "Sunday"]);
        (item.GetProperty("priceDecimals").GetInt32(), item.GetProperty("unitDecimals").GetInt32(), item.GetProperty("priceMoveLimitPercent").GetDecimal())
            .ShouldBe((6, 2, 2.25m));

        var page = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{FundUnitHttp.SettingsPath(world.FundId)}?page=2&pageSize=1", world.Admin), HttpStatusCode.OK);
        (page.GetProperty("items").EnumerateArray().Single().GetProperty("id").GetGuid(), page.GetProperty("totalCount").GetInt32()).ShouldBe((id, 3));
    }

    [Test]
    public async Task APendingRow_IsReplacedAsAWhole_AndDeleted()
    {
        var world = await CreateAsync();
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(10));
        var rowVersion = FundHttp.Text(await ItemAsync(world, id), "rowVersion");

        var same = await PutAsync(world, id, Today.AddDays(10), rowVersion, new { priceDecimals = 5 });
        same.StatusCode.ShouldBe(HttpStatusCode.NoContent, await same.Content.ReadAsStringAsync());
        var stale = await PutAsync(world, id, Today.AddDays(20), rowVersion);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        (await FundHttp.JsonAsync(await PutAsync(world, id, Today.AddDays(20), null), HttpStatusCode.BadRequest))
            .GetProperty("errors").TryGetProperty("RowVersion", out _).ShouldBeTrue();
        rowVersion = FundHttp.Text(await ItemAsync(world, id), "rowVersion");
        (await PutAsync(world, id, Today.AddDays(20), rowVersion, new { pricingWeekdays = new[] { "Friday" }, priceMoveLimitPercent = 100 }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var changed = await ItemAsync(world, id);
        FundHttp.Text(changed, "effectiveFrom").ShouldBe(Day(20));
        changed.GetProperty("pricingWeekdays").EnumerateArray().Single().GetString().ShouldBe("Friday");
        (changed.GetProperty("priceDecimals").GetInt32(), changed.GetProperty("priceMoveLimitPercent").GetDecimal()).ShouldBe((4, 100m));

        (await DeleteAsync(world, id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantHttp.Send(HttpMethod.Get, FundUnitHttp.SettingsPath(world.FundId, id), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task ARowInEffect_IsNotChangedAndNotDeleted()
    {
        var world = await CreateAsync();
        var first = (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Single().GetProperty("id").GetGuid();
        var reached = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(10));
        await MoveAsync(reached, Today);

        foreach (var id in new[] { first, reached })
        {
            var item = await ItemAsync(world, id);
            FundHttp.Text(item, "state").ShouldBe("InEffect");
            foreach (var response in new[]
                     {
                         await PutAsync(world, id, Today.AddDays(20), FundHttp.Text(item, "rowVersion")), await DeleteAsync(world, id)
                     })
            {
                response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
                (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("unit_pricing_settings_in_effect");
            }
        }

        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Count.ShouldBe(2);
    }

    [Test]
    public async Task TheFirstDay_IsAfterToday_AndFreeOnTheFund()
    {
        var world = await CreateAsync();
        var other = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(5));
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(10));
        var rowVersion = FundHttp.Text(await ItemAsync(world, id), "rowVersion");
        const string late = "EffectiveFrom must be after today (UTC).";
        const string taken = "The fund already has pricing settings from this date.";

        await FundHttp.ShouldRefuseAsync(await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today), "EffectiveFrom", late);
        await FundHttp.ShouldRefuseAsync(await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(5)), "EffectiveFrom", taken);
        await FundHttp.ShouldRefuseAsync(await PutAsync(world, id, Today, rowVersion), "EffectiveFrom", late);
        await FundHttp.ShouldRefuseAsync(await PutAsync(world, id, Today.AddDays(5), rowVersion), "EffectiveFrom", taken);

        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Skip(1).Select(row => row.GetProperty("id").GetGuid()).ShouldBe([other, id]);
    }

    /// <summary>R9: a body always carries a whole row.</summary>
    [Test]
    public async Task ABody_CarriesAWholeRow_AndEachFieldKeepsItsShape()
    {
        var world = await CreateAsync();
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(10));
        string[] fields =
        [
            "EffectiveFrom", "PricingWeekdays", "PriceDecimals", "UnitDecimals", "PriceMoveLimitPercent", "CutOffTime", "MinimumApplicationAmount",
            "MinimumHoldingUnits"
        ];

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Post, FundUnitHttp.SettingsPath(world.FundId)), (HttpMethod.Put, FundUnitHttp.SettingsPath(world.FundId, id))
                 })
        {
            var empty = await FundHttp.JsonAsync(await TenantHttp.Send(method, path, world.Admin, new { rowVersion = "AAAAAAAAB9E=" }), HttpStatusCode.BadRequest);
            empty.GetProperty("errors").EnumerateObject().Select(field => field.Name).ShouldBe(fields, ignoreOrder: true);
            var shapes = await FundHttp.JsonAsync(
                await TenantHttp.Send(method, path, world.Admin, FundUnitHttp.SettingsBody(Today.AddDays(30), new
                {
                    pricingWeekdays = new[] { "Someday" },
                    priceDecimals = -1,
                    unitDecimals = 1.5m,
                    priceMoveLimitPercent = 100.01m,
                    cutOffTime = "24:00",
                    minimumApplicationAmount = -1m,
                    minimumHoldingUnits = -1m,
                    rowVersion = "AAAAAAAAB9E="
                })),
                HttpStatusCode.BadRequest);
            shapes.GetProperty("errors").EnumerateObject().Select(field => field.Name).ShouldBe(fields[1..], ignoreOrder: true);
        }
    }

    /// <summary>Fund-dealing R4: the cut-off and the two minimums are dated with the row, and a set-up may state them.</summary>
    [Test]
    public async Task TheDealingFields_AreSetWithTheUnit_AndDatedWithARow()
    {
        var world = await FundWorld.CreateAsync();
        await FundUnitHttp.SetUpAsync(
            world.Admin, world.FundId, new { cutOffTime = "21:30", minimumApplicationAmount = 1000.50m, minimumHoldingUnits = 500.1234m });
        var id = await FundUnitHttp.AddSettingsAsync(
            world.Admin, world.FundId, Today.AddDays(1), new { cutOffTime = "00:00", minimumHoldingUnits = 0.12345678m, unitDecimals = 8 });
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundUnitHttp.SetUpAsync(world.Admin, second, new { symbol = "NGF" });

        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Select(Dealing).ShouldBe(
            [("21:30", 1000.50m, 500.1234m), ("00:00", 0m, 0.12345678m)]);
        (await FundUnitHttp.SettingsAsync(world.Admin, second)).Select(Dealing).ShouldBe([("02:00", 0m, 0m)]);

        (await PutAsync(
                world, id, Today.AddDays(1), FundHttp.Text(await ItemAsync(world, id), "rowVersion"),
                new { cutOffTime = "23:59", minimumApplicationAmount = 2m, minimumHoldingUnits = 3m }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Dealing(await ItemAsync(world, id)).ShouldBe(("23:59", 2m, 3m));
    }

    [TestCase("2:00", "CutOffTime", "CutOffTime must be a time of day in UTC as HH:mm, from 00:00 to 23:59.")]
    [TestCase("02:00:00", "CutOffTime", "CutOffTime must be a time of day in UTC as HH:mm, from 00:00 to 23:59.")]
    [TestCase("noon", "CutOffTime", "CutOffTime must be a time of day in UTC as HH:mm, from 00:00 to 23:59.")]
    public async Task ACutOff_IsATimeOfDay(string cutOffTime, string field, string message)
    {
        var world = await CreateAsync();

        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1), new { cutOffTime }), field, message);
    }

    /// <summary>Fund-dealing R4: the least application has the decimals of the base currency, the least holding those of the
    /// units of its own row; on the set-up too.</summary>
    [Test]
    public async Task TheMinimums_HaveTheDecimalsOfTheirMeasure()
    {
        var world = await FundWorld.CreateAsync();
        const string amount = "MinimumApplicationAmount must be 0 or more, with at most 2 decimal places.";
        const string units = "MinimumHoldingUnits must be 0 or more, with at most 3 decimal places.";

        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostAsync(world.Admin, world.FundId, new { minimumApplicationAmount = 0.001m }), "MinimumApplicationAmount", amount);
        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostAsync(world.Admin, world.FundId, new { unitDecimals = 3, minimumHoldingUnits = 0.0001m }), "MinimumHoldingUnits", units);
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1), new { minimumApplicationAmount = 0.001m }),
            "MinimumApplicationAmount", amount);
        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1), new { unitDecimals = 3, minimumHoldingUnits = 0.0001m }),
            "MinimumHoldingUnits", units);
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(1));
        await FundHttp.ShouldRefuseAsync(
            await PutAsync(
                world, id, Today.AddDays(1), FundHttp.Text(await ItemAsync(world, id), "rowVersion"), new { minimumApplicationAmount = 0.001m }),
            "MinimumApplicationAmount", amount);
    }

    /// <summary>Fund-pricing-errors R4: the two fields are dated with the row and may be left out of every body, also of one that
    /// replaces a row; then they have their starting values.</summary>
    [Test]
    public async Task ThePricingErrorFields_AreOptional_AndDatedWithARow()
    {
        var world = await FundWorld.CreateAsync();
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId, new { pricingErrorThresholdPercent = 0.25m, minimumCompensationAmount = 5.00m });
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(1));
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundUnitHttp.SetUpAsync(world.Admin, second, new { symbol = "NGF" });

        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Select(PricingErrors).ShouldBe([(0.25m, 5m), (0.30m, 0m)]);
        (await FundUnitHttp.SettingsAsync(world.Admin, second)).Select(PricingErrors).ShouldBe([(0.30m, 0m)]);

        await ReplaceAsync(new { pricingErrorThresholdPercent = 100m, minimumCompensationAmount = 0.01m });
        PricingErrors(await ItemAsync(world, id)).ShouldBe((100m, 0.01m));
        await ReplaceAsync(null);
        PricingErrors(await ItemAsync(world, id)).ShouldBe((0.30m, 0m));

        async Task ReplaceAsync(object? with) =>
            (await PutAsync(world, id, Today.AddDays(1), FundHttp.Text(await ItemAsync(world, id), "rowVersion"), with))
                .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    /// <summary>Fund-pricing-errors R4: each keeps its shape on the set-up and on the two writes of a row.</summary>
    [Test]
    public async Task APricingErrorField_OutsideItsShape_IsRefused()
    {
        const string threshold = "PricingErrorThresholdPercent must be above 0 and at most 100, with at most 2 decimal places.";
        const string minimum = "MinimumCompensationAmount must be 0 or more, with at most 2 decimal places.";
        var world = await FundWorld.CreateAsync();
        await RefuseAsync(with => FundUnitHttp.PostAsync(world.Admin, world.FundId, with));
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        await RefuseAsync(with => FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1), with));
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(1));
        var rowVersion = FundHttp.Text(await ItemAsync(world, id), "rowVersion");
        await RefuseAsync(with => PutAsync(world, id, Today.AddDays(1), rowVersion, with));

        async Task RefuseAsync(Func<object, Task<HttpResponseMessage>> send)
        {
            foreach (var percent in new[] { 0m, -0.3m, 100.01m, 0.305m })
            {
                await FundHttp.ShouldRefuseAsync(
                    await send(new { pricingErrorThresholdPercent = percent }), "PricingErrorThresholdPercent", threshold);
            }

            await FundHttp.ShouldRefuseAsync(await send(new { minimumCompensationAmount = 0.001m }), "MinimumCompensationAmount", minimum);
            await FundHttp.ShouldRefuseAsync(
                await send(new { minimumCompensationAmount = -1m }), "MinimumCompensationAmount", "MinimumCompensationAmount must be 0 or more.");
        }
    }

    /// <summary>R8, R9: a pricing day with no unit on issue is priced at the launch price, so it must still be above 0 at the
    /// decimals of a later row.</summary>
    [Test]
    public async Task PriceDecimals_AtWhichTheLaunchPriceIs0_AreRefused()
    {
        var world = await FundWorld.CreateAsync();
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId, new { launchPrice = 0.04m });
        const string message = "The launch price of the fund rounds to 0 at this number of decimal places.";

        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1), new { priceDecimals = 1 }), "PriceDecimals", message);
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(1), new { priceDecimals = 2 });
        await FundHttp.ShouldRefuseAsync(
            await PutAsync(world, id, Today.AddDays(1), FundHttp.Text(await ItemAsync(world, id), "rowVersion"), new { priceDecimals = 0 }),
            "PriceDecimals",
            message);
    }

    [Test]
    public async Task AFundWithNoUnit_HasNoRow_AndTakesNone()
    {
        var world = await FundWorld.CreateAsync();

        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).ShouldBeEmpty();
        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1)), "", "The fund has no unit.");
    }

    [Test]
    public async Task AClosedFund_TakesNoWrite_AndIsStillRead()
    {
        var world = await CreateAsync();
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(10));
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(1)), "", "The fund is closed.");
        await FundHttp.ShouldRefuseAsync(
            await PutAsync(world, id, Today.AddDays(20), FundHttp.Text(await ItemAsync(world, id), "rowVersion")), "", "The fund is closed.");
        await FundHttp.ShouldRefuseAsync(await DeleteAsync(world, id), "", "The fund is closed.");
        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Count.ShouldBe(2);
    }

    [Test]
    public async Task ARowOfAnotherFund_AndAnUnknownRow_Return404()
    {
        var world = await CreateAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundUnitHttp.SetUpAsync(world.Admin, second, new { symbol = "NGF" });
        var id = await FundUnitHttp.AddSettingsAsync(world.Admin, second, Today.AddDays(10));

        foreach (var unknown in new[] { id, Guid.NewGuid() })
        {
            (await TenantHttp.Send(HttpMethod.Get, FundUnitHttp.SettingsPath(world.FundId, unknown), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await PutAsync(world, unknown, Today.AddDays(20), "AAAAAAAAB9E=")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await DeleteAsync(world, unknown)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    /// <summary>R1: a <c>tenantId</c> in a query or a body is refused on every route of the unit and its settings.</summary>
    [Test]
    public async Task ACallerOfATenant_NamesNoTenant()
    {
        var world = await FundWorld.ForAsync("North Advisory", "north-advisory");
        var tenantId = world.Tenant.PublicId;
        const string message = "TenantId cannot be set.";
        await FundHttp.ShouldRefuseAsync(await FundUnitHttp.PostAsync(world.Admin, world.FundId, new { tenantId }), "TenantId", message);
        await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        var pending = await FundUnitHttp.AddSettingsAsync(world.Admin, world.FundId, Today.AddDays(10));
        var rowVersion = (await ItemAsync(world, pending)).GetProperty("rowVersion").GetString();

        await FundHttp.ShouldRefuseAsync(
            await FundUnitHttp.PostSettingsAsync(world.Admin, world.FundId, Today.AddDays(20), new { tenantId }), "TenantId", message);
        await FundHttp.ShouldRefuseAsync(await PutAsync(world, pending, Today.AddDays(20), rowVersion, new { tenantId }), "TenantId", message);
        var query = $"?tenantId={tenantId}";
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Delete, FundUnitHttp.SettingsPath(world.FundId, pending) + query, world.Admin), "TenantId", message);
        foreach (var path in new[] { FundUnitHttp.SettingsPath(world.FundId), FundUnitHttp.SettingsPath(world.FundId, pending) })
        {
            foreach (var token in new[] { world.Admin, world.Officer })
            {
                await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, path + query, token), "TenantId", message);
            }

            (await TenantHttp.Send(HttpMethod.Get, path + query, world.System)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }

        (await FundUnitHttp.SettingsAsync(world.Admin, world.FundId)).Count.ShouldBe(2);
    }

    private static (string?, decimal, decimal) Dealing(JsonElement row) =>
        (FundHttp.Text(row, "cutOffTime"), row.GetProperty("minimumApplicationAmount").GetDecimal(), row.GetProperty("minimumHoldingUnits").GetDecimal());

    private static (decimal?, decimal?) PricingErrors(JsonElement row) =>
        (row.TryGetProperty("pricingErrorThresholdPercent", out var threshold) ? threshold.GetDecimal() : null,
            row.TryGetProperty("minimumCompensationAmount", out var minimum) ? minimum.GetDecimal() : null);

    private static string Day(int fromToday) => Today.AddDays(fromToday).ToString("yyyy-MM-dd");

    private static Task<HttpResponseMessage> PutAsync(FundWorld world, Guid id, DateOnly effectiveFrom, string? rowVersion, object? with = null)
    {
        var body = FundUnitHttp.SettingsBody(effectiveFrom, with);
        body["rowVersion"] = rowVersion;
        return TenantHttp.Send(HttpMethod.Put, FundUnitHttp.SettingsPath(world.FundId, id), world.Admin, body);
    }

    private static Task<HttpResponseMessage> DeleteAsync(FundWorld world, Guid id) =>
        TenantHttp.Send(HttpMethod.Delete, FundUnitHttp.SettingsPath(world.FundId, id), world.Admin);

    private static async Task<JsonElement> ItemAsync(FundWorld world, Guid id) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, FundUnitHttp.SettingsPath(world.FundId, id), world.Admin), HttpStatusCode.OK);

    /// <summary>Moves the first day of a row, as time does.</summary>
    private static async Task MoveAsync(Guid settingsId, DateOnly effectiveFrom)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [UnitPricingSettings] SET [EffectiveFrom] = {effectiveFrom} WHERE [PublicId] = {settingsId}");
    }
}
