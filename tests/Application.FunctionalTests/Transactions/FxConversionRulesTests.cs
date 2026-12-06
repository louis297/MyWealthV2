using System.Net;
using System.Text.Json;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>FX conversions R16: a conversion leg counts as another transaction, so an Opening after it is refused.</summary>
[Parallelizable]
public class FxConversionRulesTests : TestBase
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task Opening_OnEitherAccountAfterAConversion_Returns400(bool onFrom)
    {
        var world = await FxWorld.CreateExternalAsync();
        await world.FundNzdAsync(100m);
        await LegAccountsFixture.ReadIdAsync(await FxConversionTests.PostAsync(
            world.Legs.TenantAdmin.AccessToken,
            FxConversionTests.ExternalBody(world.NzdAccountId, world.UsdAccountId, 10m, 5.91m)));

        var response = await HandEntryHttp.PostAsync(world.Legs.TenantAdmin.AccessToken, HandEntryHttp.CashEntry(
            HandEntryHttp.OpeningPath, onFrom ? world.NzdAccountId : world.UsdAccountId, 50m, "2026-11-10T10:00:00Z"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetRawText().ShouldContain("Opening");
    }
}
