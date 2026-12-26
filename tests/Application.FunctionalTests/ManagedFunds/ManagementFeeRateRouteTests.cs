using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund charges R1, R4 to R6 and R36 (docs/features/fund-charges.md): the management fee rates of a fund, by their
/// routes.</summary>
[Parallelizable]
public class ManagementFeeRateRouteTests : TestBase
{
    private static DateOnly Today => FundChargeHttp.Today;

    private static (HttpMethod Method, string Path, object? Body)[] Routes(Guid fundId, Guid rateId) =>
    [
        (HttpMethod.Get, FundChargeHttp.RatesPath(fundId), null),
        (HttpMethod.Get, FundChargeHttp.RatesPath(fundId, rateId), null),
        (HttpMethod.Post, FundChargeHttp.RatesPath(fundId), FundChargeHttp.RateBody(Today.AddDays(30))),
        (HttpMethod.Put, FundChargeHttp.RatesPath(fundId, rateId),
            FundChargeHttp.RateBody(Today.AddDays(30), with: new { rowVersion = FundChargeHttp.AnyRowVersion })),
        (HttpMethod.Delete, FundChargeHttp.RatesPath(fundId, rateId), null)
    ];

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect_OnEveryRoute()
    {
        foreach (var (method, path, body) in Routes(Guid.NewGuid(), Guid.NewGuid()))
        {
            var response = await TenantHttp.Send(method, path, accessToken: null, body);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task ATenantAdminWrites_TheOfficerAndTheSystemAdminRead_AndNobodyElseDoes()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(1));

        foreach (var (method, path, body) in Routes(world.FundId, id))
        {
            foreach (var token in new[] { world.Adviser, world.Customer })
            {
                (await TenantHttp.Send(method, path, token, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
            }

            foreach (var token in new[] { world.Officer, world.System })
            {
                (await TenantHttp.Send(method, path, token, body)).StatusCode.ShouldBe(
                    method == HttpMethod.Get ? HttpStatusCode.OK : HttpStatusCode.Forbidden, $"{method} {path}");
            }
        }
    }

    [Test]
    public async Task AFundOfAnotherTenant_Returns404_OnEveryRoute()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var id = await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(1));

        foreach (var (method, path, body) in Routes(world.FundId, id))
        {
            (await TenantHttp.Send(method, path, other.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {path}");
        }

        (await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.RatesPath(world.FundId))).Count.ShouldBe(1);
    }

    /// <summary>A fund needs no unit and no account to have a rate (R4).</summary>
    [Test]
    public async Task ARateIsAdded_AndTheListIsByItsFirstDay()
    {
        var world = await FundWorld.CreateAsync();
        (await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.RatesPath(world.FundId))).ShouldBeEmpty();
        var later = await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(60), 0m);

        var response = await TenantHttp.Send(
            HttpMethod.Post, FundChargeHttp.RatesPath(world.FundId), world.Admin, FundChargeHttp.RateBody(Today.AddDays(1), 1.0525m));

        var id = await FundChargeHttp.CreatedAsync(response);
        response.Headers.Location!.ToString().ShouldBe(FundChargeHttp.RatesPath(world.FundId, id));
        await MoveAsync(id, Today);
        var rows = await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.RatesPath(world.FundId));
        rows.Select(row => (row.GetProperty("id").GetGuid(), FundHttp.Text(row, "effectiveFrom"), row.GetProperty("ratePercent").GetDecimal(),
                FundHttp.Text(row, "state")))
            .ShouldBe([(id, Day(0), 1.0525m, "InEffect"), (later, Day(60), 0m, "Pending")]);
        (await FundChargeHttp.GetAsync(world.Admin, FundChargeHttp.RatesPath(world.FundId, id))).EnumerateObject().Select(field => field.Name)
            .ShouldBe(["id", "effectiveFrom", "ratePercent", "state", "rowVersion"]);
        var page = await FundChargeHttp.GetAsync(world.Admin, $"{FundChargeHttp.RatesPath(world.FundId)}?page=2&pageSize=1");
        (page.GetProperty("items").EnumerateArray().Single().GetProperty("id").GetGuid(), page.GetProperty("totalCount").GetInt32()).ShouldBe((later, 2));
    }

    [Test]
    public async Task APendingRate_IsReplacedAndDeleted()
    {
        var world = await FundWorld.CreateAsync();
        var path = FundChargeHttp.RatesPath(world.FundId, await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(10)));
        var rowVersion = await FundChargeHttp.RowVersionAsync(world.Admin, path);

        (await PutAsync(world, path, Today.AddDays(10), 0.5m, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var stale = await PutAsync(world, path, Today.AddDays(20), 0.6m, rowVersion);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        (await FundHttp.JsonAsync(await PutAsync(world, path, Today.AddDays(20), 0.6m, null), HttpStatusCode.BadRequest))
            .GetProperty("errors").TryGetProperty("RowVersion", out _).ShouldBeTrue();
        (await PutAsync(world, path, Today.AddDays(20), 0.6m, await FundChargeHttp.RowVersionAsync(world.Admin, path)))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var changed = await FundChargeHttp.GetAsync(world.Admin, path);
        (FundHttp.Text(changed, "effectiveFrom"), changed.GetProperty("ratePercent").GetDecimal()).ShouldBe((Day(20), 0.6m));
        (await TenantHttp.Send(HttpMethod.Delete, path, world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantHttp.Send(HttpMethod.Get, path, world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ARateInEffect_IsNotChangedAndNotDeleted()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(10));
        var path = FundChargeHttp.RatesPath(world.FundId, id);
        await MoveAsync(id, Today);

        foreach (var response in new[]
                 {
                     await PutAsync(world, path, Today.AddDays(20), 0m, await FundChargeHttp.RowVersionAsync(world.Admin, path)),
                     await TenantHttp.Send(HttpMethod.Delete, path, world.Admin)
                 })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("management_fee_rate_in_effect");
        }

        (await FundChargeHttp.GetAsync(world.Admin, path)).GetProperty("ratePercent").GetDecimal().ShouldBe(1m);
    }

    [Test]
    public async Task TheFirstDay_IsAfterToday_AndFreeOnTheFund()
    {
        var world = await FundWorld.CreateAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        await FundChargeHttp.AddRateAsync(world.Admin, second, Today.AddDays(10));
        await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(5));
        var path = FundChargeHttp.RatesPath(world.FundId, await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(10)));
        var rowVersion = await FundChargeHttp.RowVersionAsync(world.Admin, path);
        const string late = "EffectiveFrom must be after today (UTC).";
        const string taken = "The fund already has a rate from that day.";

        await FundHttp.ShouldRefuseAsync(await PostAsync(world, Today), "EffectiveFrom", late);
        await FundHttp.ShouldRefuseAsync(await PostAsync(world, Today.AddDays(5)), "EffectiveFrom", taken);
        await FundHttp.ShouldRefuseAsync(await PutAsync(world, path, Today, 1m, rowVersion), "EffectiveFrom", late);
        await FundHttp.ShouldRefuseAsync(await PutAsync(world, path, Today.AddDays(5), 1m, rowVersion), "EffectiveFrom", taken);

        (await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.RatesPath(world.FundId))).Select(row => FundHttp.Text(row, "effectiveFrom"))
            .ShouldBe([Day(5), Day(10)]);
    }

    [TestCase(null)]
    [TestCase(-0.0001)]
    [TestCase(100.0001)]
    [TestCase(1.00001)]
    public async Task ARate_KeepsItsShape(double? percent)
    {
        var ratePercent = (decimal?)percent;
        var world = await FundWorld.CreateAsync();
        var path = FundChargeHttp.RatesPath(world.FundId, await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(10)));
        const string message = "RatePercent must be 0 or more and at most 100, with at most 4 decimal places.";

        await FundHttp.ShouldRefuseAsync(await PostAsync(world, Today.AddDays(1), ratePercent), "RatePercent", message);
        await FundHttp.ShouldRefuseAsync(await PutAsync(world, path, Today.AddDays(1), ratePercent, FundChargeHttp.AnyRowVersion), "RatePercent", message);
        (await FundHttp.JsonAsync(await PostAsync(world, null), HttpStatusCode.BadRequest))
            .GetProperty("errors").TryGetProperty("EffectiveFrom", out _).ShouldBeTrue();
    }

    [Test]
    public async Task AClosedFund_TakesNoWrite_AndIsStillRead()
    {
        var world = await FundWorld.CreateAsync();
        var path = FundChargeHttp.RatesPath(world.FundId, await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(10)));
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(await PostAsync(world, Today.AddDays(1)), "", "The fund is closed.");
        await FundHttp.ShouldRefuseAsync(
            await PutAsync(world, path, Today.AddDays(20), 1m, await FundChargeHttp.RowVersionAsync(world.Admin, path)), "", "The fund is closed.");
        await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Delete, path, world.Admin), "", "The fund is closed.");
        (await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.RatesPath(world.FundId))).Count.ShouldBe(1);
    }

    [Test]
    public async Task ARateOfAnotherFund_AndAnUnknownRate_Return404()
    {
        var world = await FundWorld.CreateAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        var id = await FundChargeHttp.AddRateAsync(world.Admin, second, Today.AddDays(10));

        foreach (var path in new[] { FundChargeHttp.RatesPath(world.FundId, id), FundChargeHttp.RatesPath(second, Guid.NewGuid()) })
        {
            (await TenantHttp.Send(HttpMethod.Get, path, world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await PutAsync(world, path, Today.AddDays(20), 1m, FundChargeHttp.AnyRowVersion)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TenantHttp.Send(HttpMethod.Delete, path, world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.RatesPath(second))).Count.ShouldBe(1);
    }

    /// <summary>R1: a <c>tenantId</c> in a query or a body is refused on every route.</summary>
    [Test]
    public async Task ACallerOfATenant_NamesNoTenant()
    {
        var world = await FundWorld.CreateAsync();
        var tenantId = world.Tenant.PublicId;
        const string message = "TenantId cannot be set.";
        var list = FundChargeHttp.RatesPath(world.FundId);
        var item = FundChargeHttp.RatesPath(world.FundId, await FundChargeHttp.AddRateAsync(world.Admin, world.FundId, Today.AddDays(10)));

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, list, world.Admin, FundChargeHttp.RateBody(Today.AddDays(1), with: new { tenantId })), "TenantId", message);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(
                HttpMethod.Put, item, world.Admin,
                FundChargeHttp.RateBody(Today.AddDays(1), with: new { tenantId, rowVersion = FundChargeHttp.AnyRowVersion })),
            "TenantId", message);
        await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Delete, $"{item}?tenantId={tenantId}", world.Admin), "TenantId", message);
        foreach (var path in new[] { list, item })
        {
            foreach (var token in new[] { world.Admin, world.Officer })
            {
                await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={tenantId}", token), "TenantId", message);
            }

            (await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={tenantId}", world.System)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }
    }

    private static string Day(int fromToday) => Today.AddDays(fromToday).ToString("yyyy-MM-dd");

    private static Task<HttpResponseMessage> PostAsync(FundWorld world, DateOnly? effectiveFrom, decimal? ratePercent = 1m) =>
        TenantHttp.Send(HttpMethod.Post, FundChargeHttp.RatesPath(world.FundId), world.Admin, FundChargeHttp.RateBody(effectiveFrom, ratePercent));

    private static Task<HttpResponseMessage> PutAsync(FundWorld world, string path, DateOnly effectiveFrom, decimal? ratePercent, string? rowVersion) =>
        TenantHttp.Send(HttpMethod.Put, path, world.Admin, FundChargeHttp.RateBody(effectiveFrom, ratePercent, new { rowVersion }));

    /// <summary>Moves the first day of a rate, as time does.</summary>
    private static async Task MoveAsync(Guid rateId, DateOnly effectiveFrom)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [ManagementFeeRates] SET [EffectiveFrom] = {effectiveFrom} WHERE [PublicId] = {rateId}");
    }
}
