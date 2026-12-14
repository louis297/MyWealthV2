using System.Net;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EnhancedHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-enhanced R13 to R15, R34: the indicators on the staff read.</summary>
[Parallelizable]
public class DueDiligenceIndicatorsTests : TestBase
{
    [Test]
    public async Task ACustomerWithNoRecord_HasNoIndicator_OrTheTaxResidencyAlone()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;

        Indicators(await DueDiligenceHttp.GetAsync(admin, world.Customer.PublicId)).ShouldBeEmpty();

        await TaxProfileHttp.SetAsync(admin, world.Customer.PublicId, "Overseas", true, null);

        Indicators(await DueDiligenceHttp.GetAsync(admin, world.Customer.PublicId)).ShouldBe(["TaxResidencyOverseas"]);
    }

    [Test]
    public async Task AnAddressAbroad_AndAnOverseasTaxResidency_AreReadByEveryoneWhoReadsTheRecord()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var abroad = DueDiligenceHttp.Body();
        DueDiligenceHttp.AddressOf(abroad)["lines"] = new List<object?> { "1 Example Street", "Sydney NSW 2000" };
        DueDiligenceHttp.AddressOf(abroad)["country"] = "AU";
        await DueDiligenceHttp.SaveAsync(admin, world.Customer.PublicId, abroad);
        Indicators(await DueDiligenceHttp.GetAsync(admin, world.Customer.PublicId)).ShouldBe(["AddressOverseas"]);

        await TaxProfileHttp.SetAsync(admin, world.Customer.PublicId, "Overseas", true, null);

        foreach (var token in new[] { admin, world.AdviserToken.AccessToken })
        {
            Indicators(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId))
                .ShouldBe(["AddressOverseas", "TaxResidencyOverseas"]);
        }

        await DueDiligenceHttp.SaveAsync(admin, world.Customer.PublicId, DueDiligenceHttp.Body());
        Indicators(await DueDiligenceHttp.GetAsync(admin, world.Customer.PublicId)).ShouldBe(["TaxResidencyOverseas"]);
    }

    [Test]
    public async Task AnApprovalInTheBandHigh_IsHighRiskRating_ForATenantAdmin_AndNotForTheAdviser()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        await ClearTheFlagOfHighAsync(world);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, rating: "High");

        Indicators(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).ShouldBe(["HighRiskRating"]);
        Indicators(await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task NothingIsRefused_BecauseOfAnIndicator()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        await TaxProfileHttp.SetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Overseas", true, null);

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var item = await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        item.GetProperty("status").GetString().ShouldBe("Approved");
        Level(item).ShouldBe("Standard");
    }

    private static string[] Indicators(System.Text.Json.JsonElement item) => Names(item.GetProperty("indicators"));

    /// <summary>The SystemAdmin gives the Tenant a list in which the rating High does not need the enhanced level.</summary>
    internal static async Task ClearTheFlagOfHighAsync(NominatedWorld world)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var path = $"/tenants/{world.Tenant.PublicId}";
        var item = await EvidenceHttp.ReadAsync(await TenantHttp.Send(HttpMethod.Get, path, system));
        var response = await TenantHttp.Send(HttpMethod.Put, path, system, new
        {
            name = item.GetProperty("name").GetString(),
            riskRatings = new object[]
            {
                new { name = "Low", band = "Low" },
                new { name = "Medium", band = "Medium" },
                new { name = "High", band = "High", requiresEnhanced = false }
            },
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }
}
