using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.FirmBankAccounts;

/// <summary>The firm bank account routes (docs/features/fund-charges.md R22, §8).</summary>
internal static class FirmBankHttp
{
    public static string Path(Guid tenantId, Guid? id = null) => $"/tenants/{tenantId}/firm-bank-accounts{(id is { } row ? $"/{row}" : "")}";

    public static object Body(string currency = "NZD", string? accountNumber = null) => new
    {
        currency,
        bankName = "Simulated Bank",
        accountName = "Demo Wealth Limited",
        accountNumber = accountNumber ?? ClientMoneyHttp.UniqueNumber()
    };

    public static async Task<Guid> CreateAsync(string systemToken, Guid tenantId, string currency = "NZD", string? accountNumber = null) =>
        (await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Post, Path(tenantId), systemToken, Body(currency, accountNumber)), HttpStatusCode.Created))
        .GetProperty("id").GetGuid();

    public static async Task<JsonElement> GetAsync(string systemToken, Guid tenantId, Guid id) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, Path(tenantId, id), systemToken), HttpStatusCode.OK);

    /// <summary>Disables or enables the row with its current <c>rowVersion</c>.</summary>
    public static async Task<HttpResponseMessage> SetActiveAsync(string systemToken, Guid tenantId, Guid id, bool active) =>
        await TenantHttp.Send(
            HttpMethod.Post, $"{Path(tenantId, id)}/{(active ? "enable" : "disable")}", systemToken,
            new { rowVersion = (await GetAsync(systemToken, tenantId, id)).GetProperty("rowVersion").GetString() });
}

/// <summary>Fund charges R22 (docs/features/fund-charges.md): the bank account of the firm itself, set by the SystemAdmin and
/// apart from the client money accounts and the bank accounts of its funds.</summary>
[Parallelizable]
public class FirmBankAccountsTests : TestBase
{
    private static (HttpMethod Method, string Path, object? Body)[] Routes(Guid tenantId, Guid id) =>
    [
        (HttpMethod.Get, FirmBankHttp.Path(tenantId), null),
        (HttpMethod.Get, FirmBankHttp.Path(tenantId, id), null),
        (HttpMethod.Post, FirmBankHttp.Path(tenantId), FirmBankHttp.Body()),
        (HttpMethod.Post, $"{FirmBankHttp.Path(tenantId, id)}/disable", new { rowVersion = "AAAAAAAAB9E=" }),
        (HttpMethod.Post, $"{FirmBankHttp.Path(tenantId, id)}/enable", new { rowVersion = "AAAAAAAAB9E=" })
    ];

    [Test]
    public async Task OnlyASystemAdmin_ReachesTheRoutes()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FirmBankHttp.CreateAsync(world.System, world.Tenant.PublicId);

        foreach (var (method, path, body) in Routes(world.Tenant.PublicId, id))
        {
            var anonymous = await TenantHttp.Send(method, path, accessToken: null, body);
            anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
            anonymous.Headers.Location.ShouldBeNull();
            foreach (var token in new[] { world.Admin, world.Officer, world.Adviser, world.Customer })
            {
                (await TenantHttp.Send(method, path, token, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
            }
        }
    }

    [Test]
    public async Task ARowOfAnotherTenant_AnUnknownRow_AndAnUnknownTenant_Return404()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var id = await FirmBankHttp.CreateAsync(world.System, world.Tenant.PublicId);

        foreach (var (tenantId, rowId) in new[] { (other.Tenant.PublicId, id), (world.Tenant.PublicId, Guid.NewGuid()), (Guid.NewGuid(), id) })
        {
            foreach (var (method, path, body) in Routes(tenantId, rowId).Where(route => route.Path.Contains(rowId.ToString())))
            {
                (await TenantHttp.Send(method, path, world.System, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {path}");
            }
        }

        (await TenantHttp.Send(HttpMethod.Get, FirmBankHttp.Path(Guid.NewGuid()), world.System)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Post, FirmBankHttp.Path(Guid.NewGuid()), world.System, FirmBankHttp.Body()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Create_Returns201WithLocation_AndTheItem()
    {
        var world = await FundWorld.CreateAsync();
        var path = FirmBankHttp.Path(world.Tenant.PublicId);

        var response = await TenantHttp.Send(HttpMethod.Post, path, world.System, FirmBankHttp.Body("nzd", " 02-0500-0769031-00 "));

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"{path}/{id}");
        var item = await FirmBankHttp.GetAsync(world.System, world.Tenant.PublicId, id);
        item.EnumerateObject().Select(field => field.Name).ShouldBe(
            ["id", "tenantId", "currency", "bankName", "accountName", "accountNumber", "isActive", "rowVersion", "created"]);
        item.GetProperty("tenantId").GetGuid().ShouldBe(world.Tenant.PublicId);
        (FundHttp.Text(item, "currency"), FundHttp.Text(item, "bankName"), FundHttp.Text(item, "accountName"), FundHttp.Text(item, "accountNumber"),
                item.GetProperty("isActive").GetBoolean())
            .ShouldBe(("NZD", "Simulated Bank", "Demo Wealth Limited", "02-0500-0769031-00", true));
    }

    [Test]
    public async Task Create_RefusesABodyOutsideItsShape_AndADisabledTenant()
    {
        var world = await FundWorld.CreateAsync();
        var path = FirmBankHttp.Path(world.Tenant.PublicId);

        var empty = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.System, new { isActive = true, tenantId = world.Tenant.PublicId }), HttpStatusCode.BadRequest);
        empty.GetProperty("errors").EnumerateObject().Select(row => row.Name)
            .ShouldBe(["Currency", "BankName", "AccountName", "AccountNumber", "IsActive", "TenantId"], ignoreOrder: true);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, path, world.System, FirmBankHttp.Body("ZZZ")), "Currency", "Currency must be an enabled catalog code.");

        var rowVersion = FundHttp.Text(
            await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, $"/tenants/{world.Tenant.PublicId}", world.System), HttpStatusCode.OK), "rowVersion");
        (await TenantHttp.Send(HttpMethod.Post, $"/tenants/{world.Tenant.PublicId}/disable", world.System, new { rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var disabled = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Post, path, world.System, FirmBankHttp.Body()), HttpStatusCode.BadRequest);
        (FundHttp.Text(disabled, "code"), FundHttp.Text(disabled, "target")).ShouldBe(("disabled", "tenant"));
    }

    [Test]
    public async Task OneIsActivePerCurrency_AndEveryFirmHasItsOwn()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var tenantId = world.Tenant.PublicId;
        const string message = "The firm already has an active bank account in NZD.";
        var first = await FirmBankHttp.CreateAsync(world.System, tenantId);

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, FirmBankHttp.Path(tenantId), world.System, FirmBankHttp.Body()), "Currency", message);
        await FirmBankHttp.CreateAsync(world.System, tenantId, "USD");
        await FirmBankHttp.CreateAsync(world.System, other.Tenant.PublicId);
        (await FirmBankHttp.SetActiveAsync(world.System, tenantId, first, active: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var second = await FirmBankHttp.CreateAsync(world.System, tenantId);
        await FundHttp.ShouldRefuseAsync(await FirmBankHttp.SetActiveAsync(world.System, tenantId, first, active: true), "Currency", message);

        var list = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, FirmBankHttp.Path(tenantId), world.System), HttpStatusCode.OK);
        list.GetProperty("totalCount").GetInt32().ShouldBe(3);
        list.GetProperty("items").EnumerateArray().Select(row => (FundHttp.Text(row, "currency"), row.GetProperty("isActive").GetBoolean()))
            .ShouldBe([("NZD", true), ("NZD", false), ("USD", true)]);
        list.GetProperty("items")[0].GetProperty("id").GetGuid().ShouldBe(second);
        (await FundHttp.JsonAsync(
                await TenantHttp.Send(HttpMethod.Get, $"{FirmBankHttp.Path(tenantId)}?enabledOnly=true&page=2&pageSize=1", world.System), HttpStatusCode.OK))
            .GetProperty("items").EnumerateArray().Select(row => FundHttp.Text(row, "currency")).ShouldBe(["USD"]);
    }

    /// <summary>The firm's own money, the trust account and the cash of a fund are never one bank account.</summary>
    [Test]
    public async Task AnActiveAccountNumber_IsUniqueOverTheThreeOwners()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var tenantId = world.Tenant.PublicId;
        const string client = "This account number is already in use by an active client money account.";
        const string firm = "This account number is already in use by an active firm bank account.";
        await ClientMoneyHttp.CreateAsync(world.System, other.Tenant.PublicId, ClientMoneyHttp.Body("USD", "HCN-CLIENT"));
        var fundPath = FundOutsideHttp.Path(tenantId, world.FundId, FundOutsideHttp.Bank);
        (await TenantHttp.Send(HttpMethod.Post, fundPath, world.System, FundOutsideHttp.Body(FundOutsideHttp.Bank, "USD", "HCN-FUND")))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        foreach (var number in new[] { "hcn-client", "HCN-FUND" })
        {
            await FundHttp.ShouldRefuseAsync(
                await TenantHttp.Send(HttpMethod.Post, FirmBankHttp.Path(tenantId), world.System, FirmBankHttp.Body(accountNumber: number)),
                "AccountNumber", client);
        }

        var id = await FirmBankHttp.CreateAsync(world.System, tenantId, accountNumber: "HCN-FIRM");
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, FirmBankHttp.Path(other.Tenant.PublicId), world.System, FirmBankHttp.Body(accountNumber: "hcn-firm")),
            "AccountNumber", firm);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(
                HttpMethod.Post, ClientMoneyHttp.Path(other.Tenant.PublicId), world.System, ClientMoneyHttp.Body("NZD", "HCN-FIRM")),
            "AccountNumber", firm);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, fundPath, world.System, FundOutsideHttp.Body(FundOutsideHttp.Bank, "NZD", "HCN-FIRM")),
            "AccountNumber", firm);

        (await FirmBankHttp.SetActiveAsync(world.System, tenantId, id, active: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ClientMoneyHttp.CreateAsync(world.System, other.Tenant.PublicId, ClientMoneyHttp.Body("NZD", "HCN-FIRM"));
        await FundHttp.ShouldRefuseAsync(await FirmBankHttp.SetActiveAsync(world.System, tenantId, id, active: true), "AccountNumber", client);
    }

    [Test]
    public async Task DisableAndEnable_AreIdempotent_AndNeedTheCurrentRowVersion()
    {
        var world = await FundWorld.CreateAsync();
        var tenantId = world.Tenant.PublicId;
        var id = await FirmBankHttp.CreateAsync(world.System, tenantId);
        var stale = FundHttp.Text(await FirmBankHttp.GetAsync(world.System, tenantId, id), "rowVersion");

        foreach (var active in new[] { false, false, true, true })
        {
            (await FirmBankHttp.SetActiveAsync(world.System, tenantId, id, active)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            (await FirmBankHttp.GetAsync(world.System, tenantId, id)).GetProperty("isActive").GetBoolean().ShouldBe(active);
        }

        foreach (var action in new[] { "disable", "enable" })
        {
            var path = $"{FirmBankHttp.Path(tenantId, id)}/{action}";
            (await TenantHttp.Send(HttpMethod.Post, path, world.System, new { rowVersion = stale })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await TenantHttp.Send(HttpMethod.Post, path, world.System, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    /// <summary>It holds no Customer's money and no fund's: no other list has it.</summary>
    [Test]
    public async Task ItIsNoClientMoneyAccount_AndNoBankAccountOfAFund()
    {
        var world = await FundWorld.CreateAsync();
        var tenantId = world.Tenant.PublicId;
        var id = await FirmBankHttp.CreateAsync(world.System, tenantId);

        foreach (var path in new[] { ClientMoneyHttp.Path(tenantId), FundOutsideHttp.Path(tenantId, world.FundId, FundOutsideHttp.Bank) })
        {
            (await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, world.System), HttpStatusCode.OK))
                .GetProperty("totalCount").GetInt32().ShouldBe(0, path);
            (await TenantHttp.Send(HttpMethod.Get, $"{path}/{id}", world.System)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }
}
