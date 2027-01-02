using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund income R1, R4 to R6 and R28 (docs/features/fund-income.md): the tax settings of a fund, by their routes, and what the
/// fund item says of them.</summary>
[Parallelizable]
public class FundTaxSettingsRouteTests : TestBase
{
    private static DateOnly Today => FundChargeHttp.Today;

    private static (HttpMethod Method, object? Body)[] Requests() =>
    [
        (HttpMethod.Get, null),
        (HttpMethod.Post, new { multiRatePieFrom = Today.AddDays(30) }),
        (HttpMethod.Put, new { multiRatePieFrom = Today.AddDays(30), rowVersion = FundChargeHttp.AnyRowVersion }),
        (HttpMethod.Delete, null)
    ];

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect_OnEveryRoute()
    {
        foreach (var (method, body) in Requests())
        {
            var response = await TenantHttp.Send(method, FundIncomeHttp.SettingsPath(Guid.NewGuid()), accessToken: null, body);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method}");
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task ATenantAdminWrites_TheOfficerAndTheSystemAdminRead_AndNobodyElseDoes()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(1));

        foreach (var (method, body) in Requests())
        {
            foreach (var token in new[] { world.Adviser, world.Customer })
            {
                (await TenantHttp.Send(method, FundIncomeHttp.SettingsPath(world.FundId), token, body))
                    .StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method}");
            }

            foreach (var token in new[] { world.Officer, world.System })
            {
                (await TenantHttp.Send(method, FundIncomeHttp.SettingsPath(world.FundId), token, body)).StatusCode.ShouldBe(
                    method == HttpMethod.Get ? HttpStatusCode.OK : HttpStatusCode.Forbidden, $"{method}");
            }
        }
    }

    [Test]
    public async Task AFundOfAnotherTenant_AndAnUnknownFund_Return404_OnEveryRoute()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(1));

        foreach (var (method, body) in Requests())
        {
            (await TenantHttp.Send(method, FundIncomeHttp.SettingsPath(world.FundId), other.Admin, body))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method}");
            (await TenantHttp.Send(method, FundIncomeHttp.SettingsPath(Guid.NewGuid()), world.Admin, body))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method}");
        }

        FundHttp.Text(await ReadAsync(world), "multiRatePieFrom").ShouldBe(Day(1));
    }

    /// <summary>A fund needs no unit and no account (R5).</summary>
    [Test]
    public async Task TheSettings_AreStated_AndRead()
    {
        var world = await FundWorld.CreateAsync();

        var response = await FundIncomeHttp.PostAsync(world.Admin, world.FundId, Today.AddDays(11));

        var id = await FundChargeHttp.CreatedAsync(response);
        response.Headers.Location!.ToString().ShouldBe(FundIncomeHttp.SettingsPath(world.FundId));
        var settings = await ReadAsync(world);
        settings.EnumerateObject().Select(field => field.Name).ShouldBe(
        [
            "id", "multiRatePieFrom", "state", "attributionPeriod", "calculationOption", "incomeThrough", "attributedThrough", "waitingFor", "uncountedDividends",
            "statedBy", "statedAt", "multiRatePieTo", "lastDayStatedBy", "lastDayStatedAt", "ended", "irdNumber", "rowVersion"
        ]);
        (settings.GetProperty("id").GetGuid(), FundHttp.Text(settings, "multiRatePieFrom"), FundHttp.Text(settings, "state"))
            .ShouldBe((id, Day(11), "Pending"));
        (FundHttp.Text(settings, "attributionPeriod"), FundHttp.Text(settings, "calculationOption")).ShouldBe(("Day", "Quarterly"));
        (settings.GetProperty("incomeThrough").ValueKind, settings.GetProperty("waitingFor").ValueKind).ShouldBe((JsonValueKind.Null, JsonValueKind.Null));
        settings.GetProperty("statedBy").EnumerateObject().Select(field => field.Name).ShouldBe(["id", "name"]);
        FundHttp.Text(settings.GetProperty("statedBy"), "name").ShouldBe("Tess Admin");
        settings.GetProperty("statedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
    }

    [Test]
    public async Task PendingSettings_AreChangedAndDeleted_AndTheCallerStatesThem()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));
        var rowVersion = FundHttp.Text(await ReadAsync(world), "rowVersion");

        (await FundIncomeHttp.PutAsync(world.SecondAdmin, world.FundId, Today.AddDays(42), rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var changed = await ReadAsync(world);
        FundHttp.Text(changed, "multiRatePieFrom").ShouldBe(Day(42));
        FundHttp.Text(changed.GetProperty("statedBy"), "name").ShouldBe("Tia Admin");
        var stale = await FundIncomeHttp.PutAsync(world.Admin, world.FundId, Today.AddDays(43), rowVersion);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        (await FundHttp.JsonAsync(await FundIncomeHttp.PutAsync(world.Admin, world.FundId, Today.AddDays(43), null), HttpStatusCode.BadRequest))
            .GetProperty("errors").TryGetProperty("RowVersion", out _).ShouldBeTrue();
        (await FundIncomeHttp.DeleteAsync(world.Admin, world.FundId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantHttp.Send(HttpMethod.Get, FundIncomeHttp.SettingsPath(world.FundId), world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(1));
    }

    [Test]
    public async Task SettingsInEffect_AreNotChangedAndNotDeleted()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.MoveAsync(await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11)), Today);
        var rowVersion = FundHttp.Text(await ReadAsync(world), "rowVersion");

        foreach (var response in new[]
                 {
                     await FundIncomeHttp.PutAsync(world.Admin, world.FundId, Today.AddDays(20), rowVersion),
                     await FundIncomeHttp.DeleteAsync(world.Admin, world.FundId)
                 })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("fund_tax_settings_in_effect");
        }

        var settings = await ReadAsync(world);
        (FundHttp.Text(settings, "multiRatePieFrom"), FundHttp.Text(settings, "state")).ShouldBe((Day(0), "InEffect"));
    }

    [Test]
    public async Task AFundWithSettings_TakesNoSecondRecord_AndAFundWithNone_Returns404()
    {
        var world = await FundWorld.CreateAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));

        await FundHttp.ShouldRefuseAsync(
            await FundIncomeHttp.PostAsync(world.Admin, world.FundId, Today.AddDays(12)), "", "The fund already has tax settings.");

        foreach (var response in new[]
                 {
                     await TenantHttp.Send(HttpMethod.Get, FundIncomeHttp.SettingsPath(second), world.Admin),
                     await FundIncomeHttp.PutAsync(world.Admin, second, FundHttp.StartDate, FundChargeHttp.AnyRowVersion),
                     await FundIncomeHttp.DeleteAsync(world.Admin, second)
                 })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task TheDay_IsAfterToday_AndNotBeforeTheStartDayOfTheFund()
    {
        var world = await FundWorld.CreateAsync();
        var later = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));
        await FundIncomeHttp.StateAsync(world.Admin, later, FundHttp.StartDate);
        const string late = "MultiRatePieFrom must be after today (UTC).";
        const string early = "MultiRatePieFrom cannot be before the start day of the fund.";

        foreach (var (fundId, day, message) in new[] { (world.FundId, Today, late), (later, FundHttp.StartDate.AddDays(-1), early) })
        {
            var rowVersion = FundHttp.Text(await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(fundId)), "rowVersion");
            await FundHttp.ShouldRefuseAsync(await FundIncomeHttp.PutAsync(world.Admin, fundId, day, rowVersion), "MultiRatePieFrom", message);
            (await FundIncomeHttp.DeleteAsync(world.Admin, fundId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            await FundHttp.ShouldRefuseAsync(await FundIncomeHttp.PostAsync(world.Admin, fundId, day), "MultiRatePieFrom", message);
        }

        (await FundHttp.JsonAsync(await FundIncomeHttp.PostAsync(world.Admin, world.FundId, null), HttpStatusCode.BadRequest))
            .GetProperty("errors").TryGetProperty("MultiRatePieFrom", out _).ShouldBeTrue();
    }

    [Test]
    public async Task AFundInAnotherCurrency_IsRefused()
    {
        var world = await FundWorld.CreateAsync();
        var dollars = await FundOutsideHttp.InsertFundAsync(world.Tenant.Id, "North Dollar Fund", "USD");

        await FundHttp.ShouldRefuseAsync(
            await FundIncomeHttp.PostAsync(world.Admin, dollars.PublicId, Today.AddDays(1)), "",
            "The income of a fund is worked out for a fund in NZD only.");
    }

    [Test]
    public async Task AClosedFund_TakesNoWrite_AndIsStillRead()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));
        var rowVersion = FundHttp.Text(await ReadAsync(world), "rowVersion");
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(await FundIncomeHttp.PostAsync(world.Admin, world.FundId, Today.AddDays(12)), "", "The fund is closed.");
        await FundHttp.ShouldRefuseAsync(await FundIncomeHttp.PutAsync(world.Admin, world.FundId, Today.AddDays(12), rowVersion), "", "The fund is closed.");
        await FundHttp.ShouldRefuseAsync(await FundIncomeHttp.DeleteAsync(world.Admin, world.FundId), "", "The fund is closed.");
        FundHttp.Text(await ReadAsync(world), "multiRatePieFrom").ShouldBe(Day(11));
    }

    /// <summary>R1: a <c>tenantId</c> in a query or a body is refused on every route, but not to a SystemAdmin who reads.</summary>
    [Test]
    public async Task ACallerOfATenant_NamesNoTenant()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));
        var (path, tenantId) = (FundIncomeHttp.SettingsPath(world.FundId), world.Tenant.PublicId);
        const string message = "TenantId cannot be set.";
        var (multiRatePieFrom, rowVersion) = (Today.AddDays(12), FundChargeHttp.AnyRowVersion);

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.Admin, new { multiRatePieFrom, tenantId }), "TenantId", message);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Put, path, world.Admin, new { multiRatePieFrom, rowVersion, tenantId }), "TenantId", message);
        await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Delete, $"{path}?tenantId={tenantId}", world.Admin), "TenantId", message);
        foreach (var token in new[] { world.Admin, world.Officer })
        {
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={tenantId}", token), "TenantId", message);
        }

        (await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={tenantId}", world.System)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>R28: the fund item and the list item gain two fields, <c>null</c> for a fund with no tax settings.</summary>
    [Test]
    public async Task TheFundItem_HasTheDayOfTheSettings_AndTheDayItsIncomeIsWorkedOutThrough()
    {
        var world = await FundWorld.CreateAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));

        foreach (var (fundId, day) in new[] { (world.FundId, Day(11)), (second, null) })
        {
            var listed = (await FundChargeHttp.ItemsAsync(world.Admin, FundHttp.Path)).Single(row => row.GetProperty("id").GetGuid() == fundId);
            foreach (var item in new[] { await FundHttp.GetAsync(world.Admin, fundId), listed })
            {
                (item.TryGetProperty("multiRatePieFrom", out _), item.TryGetProperty("incomeThrough", out var through)).ShouldBe((true, true));
                (FundHttp.Text(item, "multiRatePieFrom"), through.ValueKind).ShouldBe((day, JsonValueKind.Null));
            }
        }
    }

    /// <summary>R5, managed-funds R6: a fund with no account and no valued day may move its start day, and never past the first day of
    /// its income.</summary>
    [Test]
    public async Task TheStartDayOfTheFund_NeverMovesPastTheDayOfTheSettings()
    {
        var world = await FundWorld.CreateAsync();
        var fundId = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        var day = FundHttp.StartDate.AddDays(5);
        await FundIncomeHttp.StateAsync(world.Admin, fundId, day);

        await FundHttp.ShouldRefuseAsync(
            await MoveStartAsync(world, fundId, day.AddDays(1)), "StartDate",
            "The start day cannot be after the day from which the fund is a multi-rate PIE.");
        (await MoveStartAsync(world, fundId, day)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        FundHttp.Text(await FundHttp.GetAsync(world.Admin, fundId), "startDate").ShouldBe(day.ToString("yyyy-MM-dd"));
    }

    /// <summary>R5, R6: a change of the fund that was read before the settings were stated, or changed, is stale: a start day never
    /// passes the first day of income because the two were written at the same moment.</summary>
    [Test]
    public async Task AWriteOfTheSettings_MakesAnEarlierReadOfTheFundStale()
    {
        var world = await FundWorld.CreateAsync();
        var fundId = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        var day = FundHttp.StartDate;
        var beforeTheSettings = await FundHttp.RowVersionAsync(world.Admin, fundId);
        await FundIncomeHttp.StateAsync(world.Admin, fundId, day.AddDays(9));
        var beforeTheChange = await FundHttp.RowVersionAsync(world.Admin, fundId);
        var settings = FundHttp.Text(await FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(fundId)), "rowVersion");
        (await FundIncomeHttp.PutAsync(world.Admin, fundId, day.AddDays(2), settings)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var rowVersion in new[] { beforeTheSettings, beforeTheChange })
        {
            var response = await MoveStartAsync(world, fundId, day.AddDays(5), rowVersion);
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("stale_row_version");
        }

        (await MoveStartAsync(world, fundId, day.AddDays(2))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<HttpResponseMessage> MoveStartAsync(FundWorld world, Guid fundId, DateOnly startDate, string? rowVersion = null) =>
        await TenantHttp.Send(
            HttpMethod.Put, $"{FundHttp.Path}/{fundId}", world.Admin,
            new { name = "North Growth Fund", startDate, rowVersion = rowVersion ?? await FundHttp.RowVersionAsync(world.Admin, fundId) });

    private static string Day(int fromToday) => Today.AddDays(fromToday).ToString("yyyy-MM-dd");

    private static Task<JsonElement> ReadAsync(FundWorld world) =>
        FundChargeHttp.GetAsync(world.Admin, FundIncomeHttp.SettingsPath(world.FundId));
}
