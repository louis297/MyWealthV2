using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;

namespace MyWealthV2.Application.FunctionalTests.LedgerChecks;

/// <summary>
/// Ledger-check R1, R24 and §8.2, and tenant-admin-ledger-reads R1–R3, R6, R7 (example 1 rows 1 to 4): who may read
/// the check, the 404 and 400 cases, and two tenants.
/// </summary>
[Parallelizable]
public class GetLedgerCheckAccessTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await GetAsync(accessToken: null, Guid.NewGuid());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task ADeadBearer_Returns401()
    {
        (await GetAsync("not-a-token", Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AdviserAndCustomer_Return403()
    {
        // tenant-admin-ledger-reads R1: an Adviser and a Customer still cannot read the check.
        var (tenant, adviser, customer, _) = await AccountHttp.SignInTenantAdmin();
        var tokensOfOthers = new[]
        {
            (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken
        };

        foreach (var token in tokensOfOthers)
        {
            (await GetAsync(token, tenant.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task ATenantAdmin_ReadsTheCheckOfTheOwnTenant_AndAnyOtherIdIs404()
    {
        // tenant-admin-ledger-reads example 1 rows 1 and 3; R3, R6.
        var (acme, _, acmeCustomer, tara) = await AccountHttp.SignInTenantAdmin();
        var (birch, _, _, ben) = await AccountHttp.SignInTenantAdmin(
            "Birch Advisory", "birch-advisory", "ben@birch.example",
            adviserEmail: "ann@birch.example", customerEmail: "ned@birch.example");
        await Example3Async(tara.AccessToken, acmeCustomer.PublicId);
        var system = await TenantHttp.SignInSystemAdmin();

        var own = await GetAsync(tara.AccessToken, acme.PublicId);
        own.StatusCode.ShouldBe(HttpStatusCode.OK, await own.Content.ReadAsStringAsync());
        var birchOwn = await GetAsync(ben.AccessToken, birch.PublicId);
        birchOwn.StatusCode.ShouldBe(HttpStatusCode.OK, await birchOwn.Content.ReadAsStringAsync());

        var otherTenant = await GetAsync(tara.AccessToken, birch.PublicId);
        var noTenant = await GetAsync(tara.AccessToken, Guid.NewGuid());
        var acmeForBen = await GetAsync(ben.AccessToken, acme.PublicId);

        otherTenant.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        noTenant.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        acmeForBen.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(system.AccessToken, acme.PublicId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await GetAsync(system.AccessToken, birch.PublicId)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task ATenantAdmin_WithAnAccountId_OfTheOwnTenantIs200_OfAnotherTenant404_AndNotAGuid400()
    {
        // tenant-admin-ledger-reads example 1 rows 2 and 4; R7.
        var (acme, _, acmeCustomer, tara) = await AccountHttp.SignInTenantAdmin();
        var (birch, _, _, ben) = await AccountHttp.SignInTenantAdmin(
            "Birch Advisory", "birch-advisory", "ben@birch.example",
            adviserEmail: "ann@birch.example", customerEmail: "ned@birch.example");
        var e2 = await Example2Async(tara.AccessToken, acmeCustomer.PublicId);

        var own = await GetAsync(tara.AccessToken, acme.PublicId, e2.AccountId.ToString());
        own.StatusCode.ShouldBe(HttpStatusCode.OK, await own.Content.ReadAsStringAsync());
        (await GetAsync(tara.AccessToken, birch.PublicId, e2.AccountId.ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(ben.AccessToken, birch.PublicId, e2.AccountId.ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(tara.AccessToken, acme.PublicId, Guid.NewGuid().ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var notAGuid = await GetAsync(tara.AccessToken, acme.PublicId, "not-a-guid");
        notAGuid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(notAGuid)).ShouldContainKey("AccountId");
    }

    [Test]
    public async Task ATenantAdminOfADisabledTenant_Returns403_AndASystemAdminStillReadsIt()
    {
        // tenant-admin-ledger-reads R2, R3; ledger-check R1: a disabled Tenant is read by a SystemAdmin like any other.
        var (tenant, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        var system = await TenantHttp.SignInSystemAdmin();
        (await GetAsync(tokens.AccessToken, tenant.PublicId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await BankFeed.TenantDisabler.DisableAsync(tenant.Id);

        (await GetAsync(tokens.AccessToken, tenant.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetAsync(system.AccessToken, tenant.PublicId)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AMissingTenant_Returns404()
    {
        var system = await TenantHttp.SignInSystemAdmin();

        (await GetAsync(system.AccessToken, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AMissingAccount_Returns404()
    {
        var (tenant, _, _, _) = await AccountHttp.SignInTenantAdmin();
        var system = await TenantHttp.SignInSystemAdmin();

        (await GetAsync(system.AccessToken, tenant.PublicId, Guid.NewGuid().ToString()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AnAccountIdThatIsNotAGuid_Returns400OnAccountId()
    {
        var (tenant, _, _, _) = await AccountHttp.SignInTenantAdmin();
        var system = await TenantHttp.SignInSystemAdmin();

        var response = await GetAsync(system.AccessToken, tenant.PublicId, "not-a-guid");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response)).ShouldContainKey("AccountId");
    }

    [Test]
    public async Task TwoTenants_TheCheckOfOneListsAndCountsNothingOfTheOther_AndTheOthersAccountIs404()
    {
        var (north, _, northCustomer, northAdmin) = await AccountHttp.SignInTenantAdmin();
        var (south, _, southCustomer, southAdmin) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example",
            adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var northWorld = await Example3Async(northAdmin.AccessToken, northCustomer.PublicId, "North E3");
        await Example2Async(northAdmin.AccessToken, northCustomer.PublicId, "North E2");
        var southWorld = await Example3Async(southAdmin.AccessToken, southCustomer.PublicId, "South E3");
        var system = await TenantHttp.SignInSystemAdmin();

        var southCheck = await ReadAsync(south.PublicId);
        var northCheck = await ReadAsync(north.PublicId);

        Checked(southCheck).ShouldBe((1, 1));
        HoldingRows(southCheck).ShouldAllBe(row => row.GetProperty("account").GetProperty("id").GetGuid() == southWorld.AccountId);
        AccountRows(southCheck).ShouldAllBe(row => row.GetProperty("account").GetProperty("id").GetGuid() == southWorld.AccountId);
        HoldingRows(southCheck).Count.ShouldBe(1);
        AccountRows(southCheck).Count.ShouldBe(1);
        Checked(northCheck).ShouldBe((2, 2));
        HoldingRows(northCheck).ShouldAllBe(row => row.GetProperty("account").GetProperty("id").GetGuid() != southWorld.AccountId);
        HoldingRows(northCheck).Count.ShouldBe(2);

        (await GetAsync(system.AccessToken, south.PublicId, northWorld.AccountId.ToString()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
