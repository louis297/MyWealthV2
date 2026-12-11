using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R1, R20, R21: the staff read of a Customer's due diligence record.</summary>
[Parallelizable]
public class GetCustomerDueDiligenceTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        var response = await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.Path(Guid.NewGuid()), null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task SystemAdmin_AndCustomer_Return403()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.Path(world.Customer.PublicId), token))
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task DisabledTenant_Returns403()
    {
        var world = await NominatedWorld.CreateAsync();
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.Path(world.Customer.PublicId), world.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ACustomerWithNoRecord_ReadsAsTheEmptyItem_ForTheTenantAdminAndTheAssignedAdviser()
    {
        var world = await NominatedWorld.CreateAsync();

        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task TheTenantAdmin_ReadsAnyCustomerOfTheTenant()
    {
        var world = await NominatedWorld.CreateAsync();

        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId));
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AnIdThatIsNotACustomer_AndAnUnknownId_Return404()
    {
        var world = await NominatedWorld.CreateAsync();

        foreach (var id in new[] { world.OtherCustomer.PublicId, world.Adviser.PublicId, Guid.NewGuid() })
        {
            (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.Path(id), world.AdviserToken.AccessToken))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsCustomer_Returns404()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        (await DueDiligenceHttp.Send(HttpMethod.Get, DueDiligenceHttp.Path(south.Customer.PublicId), world.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId));
    }
}
