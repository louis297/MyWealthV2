using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-limits R24, R34 (docs/features/fund-limits.md): the last day on which a fund is a multi-rate PIE, by its route, and what
/// the tax settings and the fund say of it.</summary>
[Parallelizable]
public class FundLastPieDayRouteTests : TestBase
{
    private static DateOnly Today => FundChargeHttp.Today;

    private static string Day(int days) => Today.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string PathOf(Guid fundId) => $"{FundIncomeHttp.SettingsPath(fundId)}/last-day";

    private static Task<HttpResponseMessage> PutAsync(string? accessToken, Guid fundId, DateOnly? multiRatePieTo, string? rowVersion) =>
        TenantHttp.Send(HttpMethod.Put, PathOf(fundId), accessToken, new { multiRatePieTo, rowVersion });

    private static Task<JsonElement> SettingsAsync(FundWorld world) => FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId));

    private static async Task<string?> RowVersionAsync(FundWorld world) => FundHttp.Text(await SettingsAsync(world), "rowVersion");

    private static async Task StateAsync(FundWorld world, DateOnly? day) =>
        (await PutAsync(world.Admin, world.FundId, day, await RowVersionAsync(world))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    /// <summary>A fund that is a multi-rate PIE from ten days ago.</summary>
    private static async Task<FundWorld> InEffectAsync()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.MoveAsync(await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11)), Today.AddDays(-10));
        return world;
    }

    /// <summary>The last day of the settings becomes yesterday, as time does.</summary>
    private static Task PassAsync(FundWorld world) => FundIncomeDb.InDbAsync(db => db.FundTaxSettings.IgnoreQueryFilters()
        .Where(row => db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == world.FundId))
        .ExecuteUpdateAsync(row => row.SetProperty(item => item.MultiRatePieTo, Today.AddDays(-1))));

    private static async Task ShouldConflictAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(response)).Code.ShouldBe(code);
    }

    [Test]
    public async Task TheDay_IsStated_Changed_AndTakenAway()
    {
        var world = await InEffectAsync();
        var before = await SettingsAsync(world);
        before.EnumerateObject().Select(field => field.Name).ShouldBe(
        [
            "id", "multiRatePieFrom", "state", "attributionPeriod", "calculationOption", "incomeThrough", "attributedThrough", "waitingFor", "uncountedDividends", "statedBy", "statedAt",
            "multiRatePieTo", "lastDayStatedBy", "lastDayStatedAt", "ended", "irdNumber", "rowVersion"
        ]);
        ShouldHaveNoLastDay(before);

        await StateAsync(world, Today);

        var stated = await SettingsAsync(world);
        (FundHttp.Text(stated, "multiRatePieTo"), stated.GetProperty("ended").GetBoolean(), FundHttp.Text(stated, "state")).ShouldBe((Day(0), false, "InEffect"));
        stated.GetProperty("lastDayStatedBy").GetRawText().ShouldBe(before.GetProperty("statedBy").GetRawText());
        stated.GetProperty("lastDayStatedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));

        (await PutAsync(world.SecondAdmin, world.FundId, Today.AddDays(90), FundHttp.Text(stated, "rowVersion"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var changed = await SettingsAsync(world);
        (FundHttp.Text(changed, "multiRatePieTo"), FundHttp.Text(changed.GetProperty("lastDayStatedBy"), "name")).ShouldBe((Day(90), "Tia Admin"));
        FundHttp.Text(changed.GetProperty("statedBy"), "name").ShouldBe("Tess Admin");

        await StateAsync(world, null);
        ShouldHaveNoLastDay(await SettingsAsync(world));

        static void ShouldHaveNoLastDay(JsonElement settings)
        {
            foreach (var field in new[] { "multiRatePieTo", "lastDayStatedBy", "lastDayStatedAt" })
            {
                settings.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
            }

            settings.GetProperty("ended").GetBoolean().ShouldBeFalse();
        }
    }

    /// <summary>R34: the item and the list item of the fund have the day.</summary>
    [Test]
    public async Task TheFund_HasTheDay()
    {
        var world = await InEffectAsync();
        var before = await FundHttp.GetAsync(world.Admin, world.FundId);
        before.EnumerateObject().Select(field => field.Name).ShouldContain("multiRatePieTo");
        before.GetProperty("multiRatePieTo").ValueKind.ShouldBe(JsonValueKind.Null);

        await StateAsync(world, Today.AddDays(5));

        FundHttp.Text(await FundHttp.GetAsync(world.Admin, world.FundId), "multiRatePieTo").ShouldBe(Day(5));
        var list = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, FundHttp.Path, world.Admin), HttpStatusCode.OK);
        list.GetProperty("items").EnumerateArray().Where(row => row.GetProperty("id").GetGuid() == world.FundId)
            .Select(row => FundHttp.Text(row, "multiRatePieTo")).ShouldBe([Day(5)]);
    }

    [Test]
    public async Task TheDay_IsNotBeforeToday_AndNotBeforeTheFirstDay()
    {
        var world = await InEffectAsync();
        var pending = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundIncomeHttp.StateAsync(world.Admin, pending, FundHttp.StartDate.AddDays(1));
        var ofPending = FundHttp.Text(await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(pending)), "rowVersion");
        var rowVersion = await RowVersionAsync(world);

        await FundHttp.ShouldRefuseAsync(
            await PutAsync(world.Admin, world.FundId, Today.AddDays(-1), rowVersion), "MultiRatePieTo", "MultiRatePieTo cannot be before today (UTC).");
        await FundHttp.ShouldRefuseAsync(
            await PutAsync(world.Admin, pending, FundHttp.StartDate, ofPending), "MultiRatePieTo", "MultiRatePieTo cannot be before MultiRatePieFrom.");
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Put, PathOf(world.FundId), world.Admin, new { rowVersion }), "MultiRatePieTo",
            "MultiRatePieTo is required; send null to remove it.");
        (await FundHttp.JsonAsync(await PutAsync(world.Admin, world.FundId, Today, null), HttpStatusCode.BadRequest))
            .GetProperty("errors").TryGetProperty("RowVersion", out _).ShouldBeTrue();
        await ShouldConflictAsync(await PutAsync(world.Admin, world.FundId, Today, FundChargeHttp.AnyRowVersion), "stale_row_version");
        (await SettingsAsync(world)).GetProperty("multiRatePieTo").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>R24: a change of pending settings keeps the first day on or before the last, and a delete takes the last day with
    /// them.</summary>
    [Test]
    public async Task PendingSettings_KeepTheirFirstDayBeforeTheLast()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));
        await StateAsync(world, Today.AddDays(40));

        await FundHttp.ShouldRefuseAsync(
            await FundIncomeHttp.PutAsync(world.Admin, world.FundId, Today.AddDays(41), await RowVersionAsync(world)), "MultiRatePieFrom",
            "MultiRatePieFrom cannot be after MultiRatePieTo.");
        (await FundIncomeHttp.PutAsync(world.Admin, world.FundId, Today.AddDays(40), await RowVersionAsync(world))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        FundHttp.Text(await SettingsAsync(world), "multiRatePieTo").ShouldBe(Day(40));

        (await FundIncomeHttp.DeleteAsync(world.Admin, world.FundId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(60));
        (await SettingsAsync(world)).GetProperty("multiRatePieTo").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>R24: once the last day has passed, what the settings state is fixed. The IRD number is no part of it.</summary>
    [Test]
    public async Task SettingsThatHaveEnded_TakeNoWrite_ButTheIrdNumber()
    {
        var world = await InEffectAsync();
        await StateAsync(world, Today);
        await PassAsync(world);
        var settings = await SettingsAsync(world);
        settings.GetProperty("ended").GetBoolean().ShouldBeTrue();
        var rowVersion = FundHttp.Text(settings, "rowVersion");

        foreach (var response in new[]
                 {
                     await FundIncomeHttp.PostAsync(world.Admin, world.FundId, Today.AddDays(20)),
                     await FundIncomeHttp.PutAsync(world.Admin, world.FundId, Today.AddDays(20), rowVersion),
                     await FundIncomeHttp.DeleteAsync(world.Admin, world.FundId),
                     await PutAsync(world.Admin, world.FundId, Today.AddDays(20), rowVersion),
                     await PutAsync(world.Admin, world.FundId, null, rowVersion)
                 })
        {
            await ShouldConflictAsync(response, "fund_tax_settings_ended");
        }

        (await TenantHttp.Send(
            HttpMethod.Put, $"{FundIncomeHttp.SettingsPath(world.FundId)}/ird-number", world.Admin, new { irdNumber = "49091850", rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var after = await SettingsAsync(world);
        (FundHttp.Text(after, "irdNumber"), FundHttp.Text(after, "multiRatePieTo")).ShouldBe(("049091850", Day(-1)));
    }

    [Test]
    public async Task AClosedFund_AndAFundWithNoSettings_TakeNone()
    {
        var world = await InEffectAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        (await PutAsync(world.Admin, second, Today, FundChargeHttp.AnyRowVersion)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var rowVersion = await RowVersionAsync(world);
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(await PutAsync(world.Admin, world.FundId, Today, rowVersion), "", "The fund is closed.");
    }

    [Test]
    public async Task AWriteOfTheDay_MakesAnEarlierReadOfTheFundStale()
    {
        var world = await InEffectAsync();
        var before = FundHttp.Text(await FundHttp.GetAsync(world.Admin, world.FundId), "rowVersion");

        await StateAsync(world, Today.AddDays(5));

        FundHttp.Text(await FundHttp.GetAsync(world.Admin, world.FundId), "rowVersion").ShouldNotBe(before);
    }

    [Test]
    public async Task WhoMayWrite()
    {
        var world = await InEffectAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var rowVersion = await RowVersionAsync(world);
        foreach (var (token, status) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized), (world.Officer, HttpStatusCode.Forbidden), (world.System, HttpStatusCode.Forbidden),
                     (world.Adviser, HttpStatusCode.Forbidden), (world.Customer, HttpStatusCode.Forbidden), (south.Admin, HttpStatusCode.NotFound)
                 })
        {
            (await PutAsync(token, world.FundId, Today, rowVersion)).StatusCode.ShouldBe(status);
        }

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Put, PathOf(world.FundId), world.Admin, new { multiRatePieTo = Today, rowVersion, tenantId = world.Tenant.PublicId }),
            "TenantId", "TenantId cannot be set.");
        (await SettingsAsync(world)).GetProperty("multiRatePieTo").ValueKind.ShouldBe(JsonValueKind.Null);
    }
}
