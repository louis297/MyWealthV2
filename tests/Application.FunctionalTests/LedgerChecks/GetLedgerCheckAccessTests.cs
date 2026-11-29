using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;

namespace MyWealthV2.Application.FunctionalTests.LedgerChecks;

/// <summary>Ledger-check R1, R24 and §8.2: who may read the check, the 404 and 400 cases, and two tenants.</summary>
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
    public async Task TenantAdminAdviserAndCustomer_Return403()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var tokensOfOthers = new[]
        {
            tokens.AccessToken,
            (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken
        };

        foreach (var token in tokensOfOthers)
        {
            (await GetAsync(token, tenant.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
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
