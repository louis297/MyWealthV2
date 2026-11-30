using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;

namespace MyWealthV2.Application.FunctionalTests.LedgerReplays;

/// <summary>Ledger-replay R1, R2, R27, R37, R38 and §8.2, and tenant-admin-ledger-reads R1–R3, R9, R10, R12 (example 1
/// rows 5 to 9): who may repair and read, the 400 and 404 cases, and two tenants.</summary>
[Parallelizable]
public class LedgerReplayAccessTests : TestBase
{
    [Test]
    public async Task Post_WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await SendRepairAsync(accessToken: null, Body(Guid.NewGuid()));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task Post_ADeadBearer_Returns401()
    {
        (await SendRepairAsync("not-a-token", Body(Guid.NewGuid()))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Post_TenantAdminAdviserAndCustomer_Return403_AndRepairNothing()
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var tokensOfOthers = new[]
        {
            tokens.AccessToken,
            (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken
        };

        foreach (var token in tokensOfOthers)
        {
            (await SendRepairAsync(token, Body(tenant.PublicId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await LegCostAsync(world.B["B7"])).ShouldBe(-618.75m);
        (await RecordCountAsync(tenant.Id)).ShouldBe(0);
    }

    [TestCase("{}")]
    [TestCase("""{ "tenantId": null }""")]
    [TestCase("""{ "tenantId": "" }""")]
    [TestCase("""{ "tenantId": "not-a-guid" }""")]
    public async Task Post_ATenantIdMissingOrNotAGuid_Returns400OnTenantId(string json)
    {
        var system = await TenantHttp.SignInSystemAdmin();

        var response = await PostJsonAsync(system.AccessToken, json);

        (await CustodialHttp.ErrorsAsync(response)).ShouldContainKey("TenantId");
    }

    [Test]
    public async Task Post_AnUnknownTenant_Returns404()
    {
        var system = await TenantHttp.SignInSystemAdmin();

        (await SendRepairAsync(system.AccessToken, Body(Guid.NewGuid()))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("accountId", "AccountId")]
    [TestCase("instrumentId", "InstrumentId")]
    public async Task Post_AnIdThatIsNotAGuid_Returns400AtItsField(string field, string key)
    {
        var (tenant, _, _, _) = await AccountHttp.SignInTenantAdmin();
        var system = await TenantHttp.SignInSystemAdmin();
        var accountId = field == "instrumentId" ? $"\"{Guid.NewGuid()}\"" : "\"not-a-guid\"";
        var instrumentId = field == "instrumentId" ? "\"not-a-guid\"" : "null";

        var response = await PostJsonAsync(
            system.AccessToken, $$"""{ "tenantId": "{{tenant.PublicId}}", "accountId": {{accountId}}, "instrumentId": {{instrumentId}} }""");

        (await CustodialHttp.ErrorsAsync(response)).ShouldContainKey(key);
    }

    [Test]
    public async Task Post_AnInstrumentIdWithoutAnAccountId_Returns400OnAccountId()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var system = await TenantHttp.SignInSystemAdmin();

        var response = await SendRepairAsync(system.AccessToken, Body(tenant.PublicId, instrumentId: world.InstrumentId));

        var errors = await CustodialHttp.ErrorsAsync(response);
        errors["AccountId"].ShouldContain("accountId is required with instrumentId.");
        (await RecordCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task Post_AMissingAccountOrInstrument_Returns404()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var system = await TenantHttp.SignInSystemAdmin();

        (await SendRepairAsync(system.AccessToken, Body(tenant.PublicId, Guid.NewGuid()))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendRepairAsync(system.AccessToken, Body(tenant.PublicId, world.AccountId, Guid.NewGuid())))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RecordCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task Post_TwoTenants_ARepairOfOneChangesNothingOfTheOther_AndTheOthersIdsAre404()
    {
        var (north, _, northCustomer, northAdmin) = await AccountHttp.SignInTenantAdmin();
        var (south, _, southCustomer, southAdmin) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example",
            adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var northWorld = await Example2Async(northAdmin.AccessToken, northCustomer.PublicId, "North E2");
        var southWorld = await Example2Async(southAdmin.AccessToken, southCustomer.PublicId, "South E2");
        var southState = await LedgerStateAsync(south.Id);
        var system = await TenantHttp.SignInSystemAdmin();

        var result = await RepairAsync(north.PublicId);

        AccountOf(Rebuilt(result).ShouldHaveSingleItem()).ShouldBe(northWorld.AccountId);
        result.GetProperty("checked").GetInt32().ShouldBe(1);
        (await LedgerStateAsync(south.Id)).ShouldBe(southState);
        (await LegCostAsync(southWorld.B["B7"])).ShouldBe(-618.75m);
        (await RecordCountAsync(south.Id)).ShouldBe(0);

        (await SendRepairAsync(system.AccessToken, Body(north.PublicId, southWorld.AccountId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendRepairAsync(system.AccessToken, Body(north.PublicId, northWorld.AccountId, southWorld.InstrumentId)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendRepairAsync(system.AccessToken, Body(south.PublicId, northWorld.AccountId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LedgerStateAsync(south.Id)).ShouldBe(southState);
    }

    [Test]
    public async Task Get_WithoutBearer_Returns401WithoutRedirect()
    {
        foreach (var response in new[] { await GetListAsync(null, Guid.NewGuid().ToString()), await GetItemAsync(null, Guid.NewGuid()) })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task Get_AdviserAndCustomer_Return403()
    {
        // tenant-admin-ledger-reads R1: an Adviser and a Customer still cannot read the records.
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await Example2Async(tokens.AccessToken, customer.PublicId);
        var id = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();
        var tokensOfOthers = new[]
        {
            (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken
        };

        foreach (var token in tokensOfOthers)
        {
            (await GetListAsync(token, tenant.PublicId.ToString())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await GetListAsync(token, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await GetItemAsync(token, id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task List_ATenantAdmin_NamesNoTenant_AndReadsTheRecordsOfTheOwnTenantOnly()
    {
        // tenant-admin-ledger-reads example 1 rows 6 and 7; R3, R9.
        var (acme, _, acmeCustomer, tara) = await AccountHttp.SignInTenantAdmin();
        var (birch, _, birchCustomer, ben) = await AccountHttp.SignInTenantAdmin(
            "Birch Advisory", "birch-advisory", "ben@birch.example",
            adviserEmail: "ann@birch.example", customerEmail: "ned@birch.example");
        var e2 = await Example2Async(tara.AccessToken, acmeCustomer.PublicId);
        var acmeId = Rebuilt(await RepairAsync(acme.PublicId)).Single().GetProperty("id").GetGuid();

        var taraList = await ReadOkAsync(await GetListAsync(tara.AccessToken, null));
        var taraOfE2 = await ReadOkAsync(await GetListAsync(tara.AccessToken, null, e2.AccountId.ToString()));
        var benList = await ReadOkAsync(await GetListAsync(ben.AccessToken, null));

        Items(taraList).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([acmeId]);
        Items(taraList).Single().GetProperty("tenantId").GetGuid().ShouldBe(acme.PublicId);
        Items(taraOfE2).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([acmeId]);
        Items(benList).ShouldBeEmpty();
        benList.GetProperty("totalCount").GetInt32().ShouldBe(0);
        (await GetListAsync(ben.AccessToken, null, e2.AccountId.ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetListAsync(ben.AccessToken, null, instrumentId: e2.InstrumentId.ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var birchWorld = await Example2Async(ben.AccessToken, birchCustomer.PublicId, "Birch E2");
        (await GetListAsync(tara.AccessToken, null, birchWorld.AccountId.ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetListAsync(tara.AccessToken, null, instrumentId: birchWorld.InstrumentId.ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetListAsync(tara.AccessToken, null, Guid.NewGuid().ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _ = birch;
    }

    [TestCase("own")]
    [TestCase("other")]
    [TestCase("")]
    [TestCase("not-a-guid")]
    public async Task List_ATenantAdmin_WithATenantId_Returns400OnTenantId(string sent)
    {
        // tenant-admin-ledger-reads example 1 row 5; R9: a TenantAdmin never names a Tenant, not even the own one.
        var (acme, _, _, tara) = await AccountHttp.SignInTenantAdmin();
        var (birch, _, _, _) = await AccountHttp.SignInTenantAdmin(
            "Birch Advisory", "birch-advisory", "ben@birch.example",
            adviserEmail: "ann@birch.example", customerEmail: "ned@birch.example");
        var tenantId = sent switch
        {
            "own" => acme.PublicId.ToString(),
            "other" => birch.PublicId.ToString(),
            _ => sent
        };

        var errors = await CustodialHttp.ErrorsAsync(await GetListAsync(tara.AccessToken, tenantId));

        errors.ShouldContainKey("TenantId");
        errors["TenantId"].ShouldBe(["tenantId cannot be set; the tenant is the caller's."]);
    }

    [Test]
    public async Task List_ATenantAdminOfADisabledTenant_Returns403()
    {
        // tenant-admin-ledger-reads R3.
        var (tenant, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        (await GetListAsync(tokens.AccessToken, null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await BankFeed.TenantDisabler.DisableAsync(tenant.Id);

        (await GetListAsync(tokens.AccessToken, null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Item_ATenantAdmin_ReadsARecordOfTheOwnTenant_AndAnotherTenantsOrAMissingOneIs404()
    {
        // tenant-admin-ledger-reads example 1 row 8; R10.
        var (acme, _, acmeCustomer, tara) = await AccountHttp.SignInTenantAdmin();
        var (birch, _, birchCustomer, ben) = await AccountHttp.SignInTenantAdmin(
            "Birch Advisory", "birch-advisory", "ben@birch.example",
            adviserEmail: "ann@birch.example", customerEmail: "ned@birch.example");
        await Example2Async(tara.AccessToken, acmeCustomer.PublicId);
        await Example2Async(ben.AccessToken, birchCustomer.PublicId, "Birch E2");
        var acmeId = Rebuilt(await RepairAsync(acme.PublicId)).Single().GetProperty("id").GetGuid();
        var birchId = Rebuilt(await RepairAsync(birch.PublicId)).Single().GetProperty("id").GetGuid();

        var own = await ReadOkAsync(await GetItemAsync(tara.AccessToken, acmeId));

        own.GetRawText().ShouldBe((await ItemAsync(acmeId)).GetRawText());
        (await GetItemAsync(tara.AccessToken, birchId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetItemAsync(ben.AccessToken, acmeId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetItemAsync(tara.AccessToken, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadOkAsync(await GetItemAsync(ben.AccessToken, birchId))).GetProperty("tenantId").GetGuid().ShouldBe(birch.PublicId);
    }

    [Test]
    public async Task Item_ATenantAdminOfADisabledTenant_Returns403()
    {
        // tenant-admin-ledger-reads R3.
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await Example2Async(tokens.AccessToken, customer.PublicId);
        var id = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();
        (await GetItemAsync(tokens.AccessToken, id)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await BankFeed.TenantDisabler.DisableAsync(tenant.Id);

        (await GetItemAsync(tokens.AccessToken, id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not-a-guid")]
    public async Task List_ATenantIdMissingOrNotAGuid_Returns400OnTenantId(string? tenantId)
    {
        var system = await TenantHttp.SignInSystemAdmin();

        (await CustodialHttp.ErrorsAsync(await GetListAsync(system.AccessToken, tenantId))).ShouldContainKey("TenantId");
    }

    [Test]
    public async Task List_AnUnknownTenant_Returns404()
    {
        var system = await TenantHttp.SignInSystemAdmin();

        (await GetListAsync(system.AccessToken, Guid.NewGuid().ToString())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("accountId", "AccountId")]
    [TestCase("instrumentId", "InstrumentId")]
    public async Task List_AnIdThatIsNotAGuid_Returns400AtItsField(string field, string key)
    {
        var (tenant, _, _, _) = await AccountHttp.SignInTenantAdmin();
        var system = await TenantHttp.SignInSystemAdmin();

        var response = await GetListAsync(
            system.AccessToken,
            tenant.PublicId.ToString(),
            field == "accountId" ? "not-a-guid" : null,
            field == "instrumentId" ? "not-a-guid" : null);

        (await CustodialHttp.ErrorsAsync(response)).ShouldContainKey(key);
    }

    [Test]
    public async Task List_AMissingAccountOrInstrument_Returns404()
    {
        var (tenant, _, _, _) = await AccountHttp.SignInTenantAdmin();
        var system = await TenantHttp.SignInSystemAdmin();

        (await GetListAsync(system.AccessToken, tenant.PublicId.ToString(), Guid.NewGuid().ToString()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetListAsync(system.AccessToken, tenant.PublicId.ToString(), instrumentId: Guid.NewGuid().ToString()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Item_AMissingRecord_Returns404()
    {
        var system = await TenantHttp.SignInSystemAdmin();

        (await GetItemAsync(system.AccessToken, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Get_TwoTenants_TheListOfOneShowsNothingOfTheOther_AndARecordNamesItsOwnTenant()
    {
        var (north, _, northCustomer, northAdmin) = await AccountHttp.SignInTenantAdmin();
        var (south, _, southCustomer, southAdmin) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example",
            adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var northWorld = await Example2Async(northAdmin.AccessToken, northCustomer.PublicId, "North E2");
        var southWorld = await Example2Async(southAdmin.AccessToken, southCustomer.PublicId, "South E2");
        var northId = Rebuilt(await RepairAsync(north.PublicId)).Single().GetProperty("id").GetGuid();
        var southId = Rebuilt(await RepairAsync(south.PublicId)).Single().GetProperty("id").GetGuid();
        var system = await TenantHttp.SignInSystemAdmin();

        Items(await ListAsync(north.PublicId)).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([northId]);
        Items(await ListAsync(south.PublicId)).Select(item => item.GetProperty("id").GetGuid()).ShouldBe([southId]);
        (await ItemAsync(southId)).GetProperty("tenantId").GetGuid().ShouldBe(south.PublicId);
        (await ItemAsync(northId)).GetProperty("tenantId").GetGuid().ShouldBe(north.PublicId);

        (await GetListAsync(system.AccessToken, north.PublicId.ToString(), southWorld.AccountId.ToString()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetListAsync(system.AccessToken, north.PublicId.ToString(), instrumentId: southWorld.InstrumentId.ToString()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetListAsync(system.AccessToken, south.PublicId.ToString(), northWorld.AccountId.ToString()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<HttpResponseMessage> PostJsonAsync(string accessToken, string json)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, RepairPath);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        return await FunctionalTestSetup.WebClient.SendAsync(request);
    }
}
