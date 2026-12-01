using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R10–R12: <c>POST /fees/advisory-schedules/preview</c>.</summary>
[Parallelizable]
public class AdvisoryFeePreviewTests : TestBase
{
    private static Dictionary<string, object?> Body(object[]? bands = null, decimal[]? values = null, string currency = "NZD") => new()
    {
        ["currency"] = currency,
        ["bands"] = bands ?? S2,
        ["values"] = values ?? [250000.00m, 800000.00m]
    };

    [Test]
    public async Task WithoutBearer_Returns401_WithoutRedirect()
    {
        var response = await Send(HttpMethod.Post, Preview, null, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task Customer_Returns403_AndADisabledTenant_Returns403()
    {
        var world = await NominatedWorld.CreateAsync();

        (await Send(HttpMethod.Post, Preview, world.CustomerToken.AccessToken, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await TenantDisabler.DisableAsync(world.Tenant.Id);
        (await Send(HttpMethod.Post, Preview, world.AdviserToken.AccessToken, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>R12: the response of §8.1.</summary>
    [Test]
    public async Task Adviser_GetsTheExampleOfTheSpec()
    {
        var world = await NominatedWorld.CreateAsync();

        var root = await PreviewAsync(world.AdviserToken.AccessToken, Body());

        root.GetProperty("currency").GetString().ShouldBe("NZD");
        var items = root.GetProperty("items").EnumerateArray().ToList();
        items.Count.ShouldBe(2);
        items[0].GetProperty("value").GetDecimal().ShouldBe(250000m);
        Bands(items[0]).ShouldBe([(0m, 0.9m, 250000m, 2250m)]);
        items[0].GetProperty("annualFee").GetDecimal().ShouldBe(2250m);
        items[0].GetProperty("effectiveRatePercent").GetDecimal().ShouldBe(0.9m);
        items[0].GetProperty("dailyAccrual").GetDecimal().ShouldBe(6.16438356m);
        items[1].GetProperty("value").GetDecimal().ShouldBe(800000m);
        Bands(items[1]).ShouldBe([(0m, 0.9m, 500000m, 4500m), (500000m, 0.7m, 300000m, 2100m)]);
        items[1].GetProperty("annualFee").GetDecimal().ShouldBe(6600m);
        items[1].GetProperty("effectiveRatePercent").GetDecimal().ShouldBe(0.825m);
        items[1].GetProperty("dailyAccrual").GetDecimal().ShouldBe(18.08219178m);
    }

    [Test]
    public async Task TenantAdminAndSystemAdmin_Return200()
    {
        var world = await NominatedWorld.CreateAsync();
        var systemAdmin = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        foreach (var token in new[] { world.TenantAdmin.AccessToken, systemAdmin })
        {
            (await PreviewAsync(token, Body(values: [600000m]))).GetProperty("items")[0]
                .GetProperty("dailyAccrual").GetDecimal().ShouldBe(14.24657534m);
        }
    }

    [Test]
    public async Task ATenantIdInTheBody_Returns400_ForEveryCaller()
    {
        var world = await NominatedWorld.CreateAsync();
        var systemAdmin = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var body = Body();
        body["tenantId"] = world.Tenant.PublicId;

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, systemAdmin })
        {
            (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Post, Preview, token, body))).Keys.ShouldContain("TenantId");
        }
    }

    private static IEnumerable<TestCaseData> InvalidSchedules()
    {
        yield return new TestCaseData(Body(bands: []), "Bands").SetName("Preview_NoBands_Returns400");
        yield return new TestCaseData(Body(bands: [Band(5m, 1m)]), "Bands[0].From").SetName("Preview_FirstBandNotAtZero_Returns400");
        yield return new TestCaseData(Body(bands: [Band(0m, 100.5m)]), "Bands[0].RatePercent").SetName("Preview_RateAbove100_Returns400");
        yield return new TestCaseData(Body(currency: "ZZZ"), "Currency").SetName("Preview_UnknownCurrency_Returns400");
    }

    [TestCaseSource(nameof(InvalidSchedules))]
    public async Task AnInvalidSchedule_Returns400_WithTheCreateFieldNames(Dictionary<string, object?> body, string field)
    {
        var world = await NominatedWorld.CreateAsync();

        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Post, Preview, world.AdviserToken.AccessToken, body)))
            .Keys.ShouldContain(field);
    }

    [TestCase(new double[0])]
    [TestCase(new[] { 1d, 2d, 3d, 4d, 5d, 6d })]
    [TestCase(new[] { 0d })]
    [TestCase(new[] { -100d })]
    [TestCase(new[] { 100.12345d })]
    public async Task InvalidValues_Return400(double[] values)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await Send(HttpMethod.Post, Preview, world.AdviserToken.AccessToken,
            Body(values: values.Select(value => (decimal)value).ToArray()));

        (await CustodialHttp.ErrorsAsync(response)).Keys.ShouldContain(key => key.StartsWith("Values"));
    }

    [Test]
    public async Task FiveValues_AreAccepted_AndNothingIsWritten()
    {
        var world = await NominatedWorld.CreateAsync();

        var root = await PreviewAsync(world.TenantAdmin.AccessToken, Body(values: [1m, 10m, 100m, 1000m, 1000000m]));

        root.GetProperty("items").GetArrayLength().ShouldBe(5);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.AdvisoryFeeSchedules.IgnoreQueryFilters().CountAsync()).ShouldBe(0);
        (await db.AdvisoryFeeBands.IgnoreQueryFilters().CountAsync()).ShouldBe(0);
    }

    private static async Task<JsonElement> PreviewAsync(string token, object body)
    {
        var response = await Send(HttpMethod.Post, Preview, token, body);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static List<(decimal From, decimal Rate, decimal Slice, decimal Fee)> Bands(JsonElement item) =>
        item.GetProperty("bands").EnumerateArray()
            .Select(band => (band.GetProperty("from").GetDecimal(), band.GetProperty("ratePercent").GetDecimal(),
                band.GetProperty("slice").GetDecimal(), band.GetProperty("fee").GetDecimal()))
            .ToList();
}
