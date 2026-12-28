using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund-tax-statements R1, R7 and R48 (docs/features/fund-tax-statements.md): the IRD number of a managed fund, on its tax
/// settings.</summary>
[Parallelizable]
public class FundIrdNumberTests : TestBase
{
    private const string Number = "49091850";
    private const string Stored = "049091850";

    private static DateOnly Today => FundChargeHttp.Today;

    private static string Path(Guid fundId) => $"{FundIncomeHttp.SettingsPath(fundId)}/ird-number";

    private static Task<HttpResponseMessage> PutAsync(string? token, Guid fundId, string? irdNumber, string? rowVersion) =>
        TenantHttp.Send(HttpMethod.Put, Path(fundId), token, new { irdNumber, rowVersion });

    private static Task<JsonElement> ReadAsync(string token, Guid fundId) => FundChargeHttp.GetAsync(token, FundIncomeHttp.SettingsPath(fundId));

    private static async Task StoreAsync(string token, Guid fundId, string? irdNumber)
    {
        var response = await PutAsync(token, fundId, irdNumber, FundHttp.Text(await ReadAsync(token, fundId), "rowVersion"));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task EachCaller_GetsItsAnswer()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(1));

        foreach (var (token, fundId, expected) in new[]
                 {
                     (null, world.FundId, HttpStatusCode.Unauthorized),
                     (world.Adviser, world.FundId, HttpStatusCode.Forbidden),
                     (world.Customer, world.FundId, HttpStatusCode.Forbidden),
                     (world.Officer, world.FundId, HttpStatusCode.Forbidden),
                     (world.System, world.FundId, HttpStatusCode.Forbidden),
                     (other.Admin, world.FundId, HttpStatusCode.NotFound),
                     (world.Admin, Guid.NewGuid(), HttpStatusCode.NotFound),
                     // A fund with no tax settings.
                     (other.Admin, other.FundId, HttpStatusCode.NotFound)
                 })
        {
            (await PutAsync(token, fundId, Number, FundChargeHttp.AnyRowVersion)).StatusCode.ShouldBe(expected);
        }

        await StoreAsync(world.Admin, world.FundId, Number);
        foreach (var token in new[] { world.Admin, world.Officer, world.System })
            FundHttp.Text(await ReadAsync(token, world.FundId), "irdNumber").ShouldBe(Stored);
    }

    /// <summary>R7: the number is no part of what the settings state, so it is written while they are pending, once they are in effect and
    /// for a Closed fund, and the statement stays as it was.</summary>
    [Test]
    public async Task TheNumber_IsStoredAndRemoved_InEveryState()
    {
        var world = await FundWorld.CreateAsync();
        var settingsId = await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));
        var before = await ReadAsync(world.Admin, world.FundId);
        FundHttp.Text(before, "irdNumber").ShouldBeNull();

        await StoreAsync(world.SecondAdmin, world.FundId, "49-091 850");
        var stored = await ReadAsync(world.Admin, world.FundId);
        FundHttp.Text(stored, "irdNumber").ShouldBe(Stored);
        foreach (var field in new[] { "multiRatePieFrom", "state", "statedBy", "statedAt" })
            stored.GetProperty(field).GetRawText().ShouldBe(before.GetProperty(field).GetRawText(), field);

        await FundIncomeHttp.MoveAsync(settingsId, Today);
        await StoreAsync(world.Admin, world.FundId, null);
        FundHttp.Text(await ReadAsync(world.Admin, world.FundId), "irdNumber").ShouldBeNull();

        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await StoreAsync(world.Admin, world.FundId, Number);
        FundHttp.Text(await ReadAsync(world.Admin, world.FundId), "irdNumber").ShouldBe(Stored);
    }

    [Test]
    public async Task AWriteThatIsNotValid_Is400_AndAStaleOne409()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));
        var rowVersion = FundHttp.Text(await ReadAsync(world.Admin, world.FundId), "rowVersion");

        foreach (var number in new[] { "", "9125568", "136410133" })
        {
            await FundHttp.ShouldRefuseAsync(
                await PutAsync(world.Admin, world.FundId, number, rowVersion), "IrdNumber", "IrdNumber is not a valid IRD number.");
        }

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Put, Path(world.FundId), world.Admin, new { rowVersion }), "IrdNumber",
            "IrdNumber is required; send null to remove it.");
        (await FundHttp.JsonAsync(await PutAsync(world.Admin, world.FundId, Number, null), HttpStatusCode.BadRequest))
            .GetProperty("errors").TryGetProperty("RowVersion", out _).ShouldBeTrue();
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(
                HttpMethod.Put, Path(world.FundId), world.Admin, new { irdNumber = Number, rowVersion, tenantId = world.Tenant.PublicId }),
            "TenantId", "TenantId cannot be set.");

        await StoreAsync(world.Admin, world.FundId, Number);
        var stale = await PutAsync(world.Admin, world.FundId, "35901981", rowVersion);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        FundHttp.Text(await ReadAsync(world.Admin, world.FundId), "irdNumber").ShouldBe(Stored);
    }

    /// <summary>R6: no line of the host has the number of a request.</summary>
    [Test]
    public async Task NoLogLine_HasTheNumber()
    {
        var world = await FundWorld.CreateAsync();
        await FundIncomeHttp.StateAsync(world.Admin, world.FundId, Today.AddDays(11));

        await StoreAsync(world.Admin, world.FundId, Number);

        var lines = FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>().Lines;
        lines.ShouldContain(line => line.Contains("SetFundIrdNumberCommand", StringComparison.Ordinal)
                                    && line.Contains(world.FundId.ToString(), StringComparison.Ordinal));
        lines.ShouldAllBe(line => !line.Contains(Number, StringComparison.Ordinal));
    }
}
