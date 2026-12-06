using System.Net;
using System.Text.Json;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>Internal transfers R11: a transfer leg counts as another transaction, so an Opening after it is refused.</summary>
[Parallelizable]
public class InternalTransferRulesTests : TestBase
{
    [Test]
    public async Task Opening_OnAnAccountThatReceivedATransfer_Returns400()
    {
        var world = await LegAccountsFixture.CreateAsync();
        await InternalTransferTests.FundAsync(world, world.NedAccountId, 100m);
        await LegAccountsFixture.ReadIdAsync(await InternalTransferTests.PostAsync(
            world.TenantAdmin.AccessToken, InternalTransferTests.Body(world.NedAccountId, world.NoraAccountId, 10m)));

        var response = await HandEntryHttp.PostAsync(world.TenantAdmin.AccessToken, HandEntryHttp.CashEntry(
            HandEntryHttp.OpeningPath, world.NoraAccountId, 50m, "2026-11-10T10:00:00Z"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetRawText().ShouldContain("Opening");
    }
}
