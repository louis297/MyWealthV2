using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed funds R17, R18 (docs/features/managed-funds.md §4.4): where the assets of a fund are held, set by the
/// SystemAdmin and apart from the firm's client money accounts and safekeeping accounts.</summary>
[Parallelizable]
public class FundBankAndSafekeepingAccountTests : TestBase
{
    private const string Bank = FundOutsideHttp.Bank;
    private const string Safekeeping = FundOutsideHttp.Safekeeping;

    [Test]
    public async Task OnlyASystemAdmin_ReachesTheRoutes([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-roles");
        var id = await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, kind);
        var tokens = new List<string>();
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@fund-party-roles", "Password1!", world.Tenant.Id);
        foreach (var person in new[]
                 {
                     adviser,
                     await TestApp.CreatePersonAsync(UserRole.ComplianceOfficer, "Olu", "olu@fund-party-roles", "Password1!", world.Tenant.Id),
                     await TestApp.CreatePersonAsync(UserRole.Customer, "Cee", "cee@fund-party-roles", "Password1!", world.Tenant.Id, adviser.Id)
                 })
        {
            tokens.Add((await TestApp.IssueAccessTokenAsync(person)).AccessToken);
        }

        tokens.Add(world.Admin);
        foreach (var (method, route, body) in Routes(world.Tenant.PublicId, world.FundId, kind, id))
        {
            var anonymous = await TenantHttp.Send(method, route, accessToken: null, body);
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {route}");
            anonymous.Headers.Location.ShouldBeNull();
            foreach (var token in tokens)
            {
                (await TenantHttp.Send(method, route, token, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {route}");
            }
        }
    }

    [Test]
    public async Task AFundOfAnotherTenant_AnUnknownFund_AndARowOfAnotherFund_Return404([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-own");
        var other = await WorldAsync("fund-party-other");
        var id = await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, kind);
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");

        foreach (var (tenantId, fundId) in new[]
                 {
                     (other.Tenant.PublicId, world.FundId), (world.Tenant.PublicId, Guid.NewGuid()), (Guid.NewGuid(), world.FundId)
                 })
        {
            foreach (var (method, route, body) in Routes(tenantId, fundId, kind, id))
            {
                (await TenantHttp.Send(method, route, world.System, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {route}");
            }
        }

        foreach (var (method, route, body) in Routes(world.Tenant.PublicId, second, kind, id).Where(row => row.Route.Contains(id.ToString())))
        {
            (await TenantHttp.Send(method, route, world.System, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {route}");
        }
    }

    [Test]
    public async Task Add_Returns201WithLocation_AndTheItemNamesTheFund([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-add");
        var path = FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind);

        var response = await TenantHttp.Send(HttpMethod.Post, path, world.System, FundOutsideHttp.Body(kind, "usd", " HCN-001 "));

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"{path}/{id}");
        var item = await FundOutsideHttp.GetAsync(world.System, world.Tenant.PublicId, world.FundId, kind, id);
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("managedFundId").GetGuid().ShouldBe(world.FundId);
        item.GetProperty("currency").GetString().ShouldBe("USD");
        item.GetProperty("accountNumber").GetString().ShouldBe("HCN-001");
        item.GetProperty("isActive").GetBoolean().ShouldBeTrue();
        item.GetProperty(kind == Bank ? "bankName" : "custodianName").GetString().ShouldBe(kind == Bank ? "Harbour Bank" : "Harbour Custody");

        var fund = await FundHttp.GetAsync(world.Admin, world.FundId);
        var shown = fund.GetProperty(kind == Bank ? "bankAccounts" : "safekeepingAccounts").EnumerateArray().ShouldHaveSingleItem();
        (shown.GetProperty("id").GetGuid(), shown.GetProperty("currency").GetString(), shown.GetProperty("accountNumber").GetString(),
            shown.GetProperty("isActive").GetBoolean()).ShouldBe((id, "USD", "HCN-001", true));
    }

    [Test]
    public async Task Add_RefusesTheBodiesThatTheTenantsOwnRouteRefuses([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-bad");
        var path = FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind);

        var empty = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Post, path, world.System, new { isActive = true }), HttpStatusCode.BadRequest);
        empty.GetProperty("errors").EnumerateObject().Select(row => row.Name).ShouldBe(
            kind == Bank
                ? ["Currency", "BankName", "AccountName", "AccountNumber", "BankConnection", "IsActive"]
                : ["Currency", "CustodianName", "AccountName", "AccountNumber", "CustodianConnection", "IsActive"],
            ignoreOrder: true);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.System, FundOutsideHttp.Body(kind, "ZZZ")),
            "Currency",
            "Currency must be an enabled catalog code.");
    }

    [Test]
    public async Task OneActivePerFundAndCurrency_AndEveryOwnerHasItsOwn([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-one");
        var path = FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind);
        var message = kind == Bank
            ? "The fund already has an active bank account in USD."
            : "The fund already has an active safekeeping account in USD.";
        var first = await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, kind);

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.System, FundOutsideHttp.Body(kind)), "Currency", message);
        await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, kind, "NZD");
        await FundOutsideHttp.AddAsync(
            world.System, world.Tenant.PublicId, await FundHttp.OpenAsync(world.Admin, "North Growth Fund"), kind);
        await AddOwnAsync(world, kind);

        (await FundOutsideHttp.SetActiveAsync(world.System, world.Tenant.PublicId, world.FundId, kind, first, active: false))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, kind);
        await FundHttp.ShouldRefuseAsync(
            await FundOutsideHttp.SetActiveAsync(world.System, world.Tenant.PublicId, world.FundId, kind, first, active: true), "Currency", message);
    }

    [Test]
    public async Task AnActiveAccountNumber_IsUniqueOverTheTwoOwners([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-number");
        var other = await WorldAsync("fund-party-number-2");
        var path = FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind);
        (await TenantHttp.Send(HttpMethod.Post, OwnPath(other.Tenant.PublicId, kind), world.System, FundOutsideHttp.Body(kind, "USD", "HCN-SHARED")))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var refused = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.System, FundOutsideHttp.Body(kind, "USD", "hcn-shared")), HttpStatusCode.BadRequest);
        refused.GetProperty("errors").EnumerateObject().Select(row => row.Name).ShouldBe(["AccountNumber"]);

        (await TenantHttp.Send(HttpMethod.Post, path, world.System, FundOutsideHttp.Body(kind, "USD", "HCN-FUND"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        refused = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Post, OwnPath(world.Tenant.PublicId, kind), world.System, FundOutsideHttp.Body(kind, "USD", "HCN-FUND")),
            HttpStatusCode.BadRequest);
        refused.GetProperty("errors").EnumerateObject().Select(row => row.Name).ShouldBe(["AccountNumber"]);
    }

    [Test]
    public async Task Add_OnAClosedFund_OrADisabledTenant_IsRefused([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-closed");
        var path = FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind);
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.System, FundOutsideHttp.Body(kind)), string.Empty, "The fund is closed.");

        await DisableTenantAsync(world);
        var disabled = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.System, FundOutsideHttp.Body(kind)), HttpStatusCode.BadRequest);
        (disabled.GetProperty("code").GetString(), disabled.GetProperty("target").GetString()).ShouldBe(("disabled", "tenant"));
    }

    [Test]
    public async Task DisableAndEnable_AreIdempotent_AndNeedTheCurrentRowVersion([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-disable");
        var id = await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, kind);
        var path = $"{FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind)}/{id}";
        var stale = (await FundOutsideHttp.GetAsync(world.System, world.Tenant.PublicId, world.FundId, kind, id)).GetProperty("rowVersion").GetString();

        foreach (var active in new[] { false, false, true, true })
        {
            (await FundOutsideHttp.SetActiveAsync(world.System, world.Tenant.PublicId, world.FundId, kind, id, active))
                .StatusCode.ShouldBe(HttpStatusCode.NoContent);
            (await FundOutsideHttp.GetAsync(world.System, world.Tenant.PublicId, world.FundId, kind, id))
                .GetProperty("isActive").GetBoolean().ShouldBe(active);
        }

        foreach (var action in new[] { "disable", "enable" })
        {
            (await TenantHttp.Send(HttpMethod.Post, $"{path}/{action}", world.System, new { rowVersion = stale }))
                .StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await TenantHttp.Send(HttpMethod.Post, $"{path}/{action}", world.System, new { }))
                .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    [Test]
    public async Task TheTenantsOwnRoutes_NeverShowARowOfAFund_AndTheFundsRoutesNeverATenants([Values(Bank, Safekeeping)] string kind)
    {
        var world = await WorldAsync("fund-party-apart");
        var fundRow = await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, kind, "NZD");
        var ownRow = await AddOwnAsync(world, kind);

        var own = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, OwnPath(world.Tenant.PublicId, kind), world.System), HttpStatusCode.OK);
        own.GetProperty("totalCount").GetInt32().ShouldBe(1);
        var ownItem = own.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        ownItem.GetProperty("id").GetGuid().ShouldBe(ownRow);
        ownItem.TryGetProperty("managedFundId", out _).ShouldBeFalse();
        var ofFund = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind), world.System), HttpStatusCode.OK);
        ofFund.GetProperty("totalCount").GetInt32().ShouldBe(1);
        ofFund.GetProperty("items").EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(fundRow);

        foreach (var (route, id) in new[]
                 {
                     (OwnPath(world.Tenant.PublicId, kind), fundRow), (FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, kind), ownRow)
                 })
        {
            (await TenantHttp.Send(HttpMethod.Get, $"{route}/{id}", world.System)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            foreach (var action in new[] { "disable", "enable" })
            {
                (await TenantHttp.Send(HttpMethod.Post, $"{route}/{id}/{action}", world.System, new { rowVersion = "AAAAAAAAB9E=" }))
                    .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            }
        }
    }

    [Test]
    public async Task List_IsPaged_AndFiltersTheActiveBankAccounts()
    {
        var world = await WorldAsync("fund-party-list");
        var usd = await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, Bank);
        await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, Bank, "NZD");
        (await FundOutsideHttp.SetActiveAsync(world.System, world.Tenant.PublicId, world.FundId, Bank, usd, active: false))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, Bank);

        (await RowsAsync("")).ShouldBe([("NZD", true), ("USD", true), ("USD", false)]);
        (await RowsAsync("?enabledOnly=true")).ShouldBe([("NZD", true), ("USD", true)]);
        (await RowsAsync("?page=2&pageSize=2")).ShouldBe([("USD", false)]);
        (await TenantHttp.Send(HttpMethod.Get, FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, Bank) + "?pageSize=101", world.System))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        async Task<(string?, bool)[]> RowsAsync(string query)
        {
            var list = await FundHttp.JsonAsync(
                await TenantHttp.Send(HttpMethod.Get, FundOutsideHttp.Path(world.Tenant.PublicId, world.FundId, Bank) + query, world.System),
                HttpStatusCode.OK);
            return [.. list.GetProperty("items").EnumerateArray().Select(row => (row.GetProperty("currency").GetString(), row.GetProperty("isActive").GetBoolean()))];
        }
    }

    [Test]
    public async Task AFundBankAccount_IsNoClientMoneyCurrency_AndOpensNoCustodialAccountOfACustomer()
    {
        var world = await WorldAsync("fund-party-currency");
        await FundOutsideHttp.AddAsync(world.System, world.Tenant.PublicId, world.FundId, Bank);
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@fund-party-currency", "Password1!", world.Tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee", "cee@fund-party-currency", "Password1!", world.Tenant.Id, adviser.Id);

        var tenant = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, $"/tenants/{world.Tenant.PublicId}", world.System), HttpStatusCode.OK);
        tenant.GetProperty("clientMoneyCurrencies").GetArrayLength().ShouldBe(0);
        await FundHttp.ShouldRefuseAsync(
            await AccountHttp.Send(HttpMethod.Post, "/accounts", world.Admin, new
            {
                customerId = customer.PublicId, name = "Ned USD", type = "Brokerage", custodyMode = "Custodial", currency = "USD"
            }),
            "Currency",
            "The tenant has no active client money account in USD, so a Custodial account cannot be opened in USD.");
    }

    private static string OwnPath(Guid tenantId, string kind) =>
        kind == Bank ? ClientMoneyHttp.Path(tenantId) : SafekeepingHttp.Path(tenantId);

    private static async Task<Guid> AddOwnAsync(World world, string kind)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, OwnPath(world.Tenant.PublicId, kind), world.System, FundOutsideHttp.Body(kind));
        return (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    private static async Task DisableTenantAsync(World world)
    {
        var tenant = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, $"/tenants/{world.Tenant.PublicId}", world.System), HttpStatusCode.OK);
        var response = await TenantHttp.Send(
            HttpMethod.Post, $"/tenants/{world.Tenant.PublicId}/disable", world.System,
            new { rowVersion = tenant.GetProperty("rowVersion").GetString() });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task<World> WorldAsync(string code)
    {
        var tenant = await TestApp.CreateTenantAsync(code, code);
        var person = await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess", $"tess@{code}", "Password1!", tenant.Id);
        var admin = (await TestApp.IssueAccessTokenAsync(person)).AccessToken;
        return new World(tenant, admin, (await TenantHttp.SignInSystemAdmin()).AccessToken, await FundHttp.OpenAsync(admin));
    }

    private static IEnumerable<(HttpMethod Method, string Route, object? Body)> Routes(Guid tenantId, Guid fundId, string kind, Guid id)
    {
        var path = FundOutsideHttp.Path(tenantId, fundId, kind);
        return
        [
            (HttpMethod.Get, path, null),
            (HttpMethod.Post, path, FundOutsideHttp.Body(kind, "NZD")),
            (HttpMethod.Get, $"{path}/{id}", null),
            (HttpMethod.Post, $"{path}/{id}/disable", new { rowVersion = "AAAAAAAAB9E=" }),
            (HttpMethod.Post, $"{path}/{id}/enable", new { rowVersion = "AAAAAAAAB9E=" })
        ];
    }

    private sealed record World(Tenant Tenant, string Admin, string System, Guid FundId);
}
