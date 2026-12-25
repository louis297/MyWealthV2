using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed funds R1 to R9 (docs/features/managed-funds.md §4.1, §4.2): the fund, who reads it and who works on it.</summary>
[Parallelizable]
public class ManagedFundsTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect_OnEveryRoute()
    {
        foreach (var (method, route, body) in Routes(Guid.NewGuid()))
        {
            var response = await TenantHttp.Send(method, route, accessToken: null, body);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {route}");
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task AdviserAndCustomer_Return403_OnEveryRoute()
    {
        var firm = await FirmAsync("fund-roles");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@fund-roles", "Password1!", firm.Tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee", "cee@fund-roles", "Password1!", firm.Tenant.Id, adviser.Id);

        foreach (var person in new[] { adviser, customer })
        {
            var token = (await TestApp.IssueAccessTokenAsync(person)).AccessToken;
            foreach (var (method, route, body) in Routes(fundId))
            {
                (await TenantHttp.Send(method, route, token, body))
                    .StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{person.Role} {method} {route}");
            }
        }
    }

    [Test]
    public async Task ComplianceOfficerAndSystemAdmin_Read_AndReturn403OnEveryWrite()
    {
        var firm = await FirmAsync("fund-readers");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        var officer = await TestApp.CreatePersonAsync(
            UserRole.ComplianceOfficer, "Olu", "olu@fund-readers", "Password1!", firm.Tenant.Id);
        var officerToken = (await TestApp.IssueAccessTokenAsync(officer)).AccessToken;
        var systemToken = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        foreach (var token in new[] { officerToken, systemToken })
        {
            (await FundHttp.GetAsync(token, fundId)).GetProperty("name").GetString().ShouldBe("North Balanced Fund");
            foreach (var (method, route, body) in Routes(fundId).Where(row => row.Method != HttpMethod.Get))
            {
                (await TenantHttp.Send(method, route, token, body))
                    .StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {route}");
            }
        }

        Names(await ListAsync(officerToken)).ShouldBe(["North Balanced Fund"]);
        Names(await ListAsync(systemToken, $"?tenantId={firm.Tenant.PublicId}")).ShouldBe(["North Balanced Fund"]);
    }

    [Test]
    public async Task List_ASystemAdminNamesTheTenant_AndNobodyElseDoes()
    {
        var firm = await FirmAsync("fund-list-tenant");
        var systemToken = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, FundHttp.Path, systemToken), "TenantId", "TenantId is required.");
        (await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}?tenantId={Guid.NewGuid()}", systemToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}?tenantId={firm.Tenant.PublicId}", firm.AdminToken),
            "TenantId",
            "TenantId cannot be set.");
    }

    [Test]
    public async Task AFundOfAnotherTenant_Returns404_AndIsInNoList()
    {
        var firm = await FirmAsync("fund-own");
        var other = await FirmAsync("fund-other");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        var rowVersion = await FundHttp.RowVersionAsync(firm.AdminToken, fundId);
        var officer = await TestApp.CreatePersonAsync(
            UserRole.ComplianceOfficer, "Oda", "oda@fund-other", "Password1!", other.Tenant.Id);
        var officerToken = (await TestApp.IssueAccessTokenAsync(officer)).AccessToken;

        foreach (var (method, route, body) in Routes(fundId, rowVersion).Where(row => row.Route != FundHttp.Path))
        {
            (await TenantHttp.Send(method, route, other.AdminToken, body))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {route}");
        }

        (await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}/{fundId}", officerToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Names(await ListAsync(other.AdminToken)).ShouldBeEmpty();
        (await FundHttp.GetAsync(firm.AdminToken, fundId)).GetProperty("rowVersion").GetString().ShouldBe(rowVersion);
    }

    [Test]
    public async Task Open_Returns201WithLocation_AndTheItemHasTheFields()
    {
        var firm = await FirmAsync("fund-open");

        var response = await TenantHttp.Send(HttpMethod.Post, FundHttp.Path, firm.AdminToken, new
        {
            name = "  North Balanced Fund ",
            baseCurrency = "nzd",
            startDate = FundHttp.StartDate,
            supervisorName = " Harbour Supervisors Limited ",
            custodianName = ""
        });

        var id = (await FundHttp.JsonAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"/managed-funds/{id}");
        var item = await FundHttp.GetAsync(firm.AdminToken, id);
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("tenantId").GetGuid().ShouldBe(firm.Tenant.PublicId);
        item.GetProperty("name").GetString().ShouldBe("North Balanced Fund");
        item.GetProperty("baseCurrency").GetString().ShouldBe("NZD");
        item.GetProperty("startDate").GetString().ShouldBe(FundHttp.StartDate.ToString("yyyy-MM-dd"));
        item.GetProperty("supervisorName").GetString().ShouldBe("Harbour Supervisors Limited");
        item.GetProperty("custodianName").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("status").GetString().ShouldBe("Open");
        item.GetProperty("isActive").GetBoolean().ShouldBeTrue();
        item.GetProperty("rowVersion").GetString().ShouldNotBeNullOrEmpty();
        foreach (var list in new[] { "accounts", "bankAccounts", "safekeepingAccounts" })
        {
            item.GetProperty(list).GetArrayLength().ShouldBe(0, list);
        }
    }

    [Test]
    public async Task Open_WithANameAFundOfTheTenantHas_Returns400_OpenOrClosed()
    {
        var firm = await FirmAsync("fund-name");
        var other = await FirmAsync("fund-name-other");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);

        await FundHttp.ShouldRefuseAsync(await OpenAsync(firm, "north balanced FUND"), "Name", "A fund with this name already exists.");
        (await FundHttp.SetOpenAsync(firm.AdminToken, fundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundHttp.ShouldRefuseAsync(await OpenAsync(firm, "North Balanced Fund"), "Name", "A fund with this name already exists.");

        (await OpenAsync(other, "North Balanced Fund")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await FundHttp.CountAsync(firm.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task Open_WithAStartDayInThePast_OrACurrencyThatIsNotEnabled_Returns400()
    {
        var firm = await FirmAsync("fund-bad");
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, FundHttp.Path, firm.AdminToken, FundHttp.Body(startDate: yesterday)),
            "StartDate",
            "StartDate cannot be in the past.");
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Post, FundHttp.Path, firm.AdminToken, FundHttp.Body(baseCurrency: "ZZZ")),
            "BaseCurrency",
            "Base currency must be an enabled catalog code.");
        (await FundHttp.CountAsync(firm.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task Change_ReplacesTheFourFields_AndNeedsTheCurrentRowVersion()
    {
        var firm = await FirmAsync("fund-change");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        var rowVersion = await FundHttp.RowVersionAsync(firm.AdminToken, fundId);
        var startDate = FundHttp.StartDate.AddDays(5);

        (await ChangeAsync(firm, fundId, "North Growth Fund", startDate, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await FundHttp.GetAsync(firm.AdminToken, fundId);
        item.GetProperty("name").GetString().ShouldBe("North Growth Fund");
        item.GetProperty("startDate").GetString().ShouldBe(startDate.ToString("yyyy-MM-dd"));
        item.GetProperty("supervisorName").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("custodianName").ValueKind.ShouldBe(JsonValueKind.Null);

        var stale = await ChangeAsync(firm, fundId, "North Income Fund", startDate, rowVersion);
        (await FundHttp.JsonAsync(stale, HttpStatusCode.Conflict)).GetProperty("code").GetString().ShouldBe("stale_row_version");
        (await FundHttp.GetAsync(firm.AdminToken, fundId)).GetProperty("name").GetString().ShouldBe("North Growth Fund");
    }

    [Test]
    public async Task Change_KeepsItsOwnName_AndRefusesTheNameOfAnotherFund()
    {
        var firm = await FirmAsync("fund-rename");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        await FundHttp.OpenAsync(firm.AdminToken, "North Growth Fund");

        await FundHttp.ShouldRefuseAsync(
            await ChangeAsync(firm, fundId, "NORTH growth fund", FundHttp.StartDate, await FundHttp.RowVersionAsync(firm.AdminToken, fundId)),
            "Name",
            "A fund with this name already exists.");
        (await ChangeAsync(firm, fundId, "NORTH Balanced Fund", FundHttp.StartDate, await FundHttp.RowVersionAsync(firm.AdminToken, fundId)))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Change_OfTheStartDay_IsRefusedOnceTheFundHasAnAccount()
    {
        var firm = await FirmAsync("fund-start");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        await FundHttp.InsertAccountAsync(fundId, "NZD", AccountStatus.Closed);
        var rowVersion = await FundHttp.RowVersionAsync(firm.AdminToken, fundId);

        await FundHttp.ShouldRefuseAsync(
            await ChangeAsync(firm, fundId, "North Balanced Fund", FundHttp.StartDate.AddDays(1), rowVersion),
            "StartDate",
            "The start day cannot change once the fund has an account.");
        (await ChangeAsync(firm, fundId, "North Growth Fund", FundHttp.StartDate, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    /// <summary>The fund has no account and is valued from its start day all the same (fund-valuation R5).</summary>
    [Test]
    public async Task Change_OfTheStartDay_IsRefusedOnceTheFundIsValued()
    {
        var firm = await FirmAsync("fund-start-valued");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        await FundValuationDb.StartOnAsync(fundId, FundValuationDb.Last);
        await ValuationRunDb.RunAsync(firm.Tenant.Id, FundValuationDb.Last);
        var rowVersion = await FundHttp.RowVersionAsync(firm.AdminToken, fundId);

        await FundHttp.ShouldRefuseAsync(
            await ChangeAsync(firm, fundId, "North Balanced Fund", FundHttp.StartDate, rowVersion),
            "StartDate",
            "The start day cannot change once the fund has been valued.");
        (await ChangeAsync(firm, fundId, "North Growth Fund", FundValuationDb.Last, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Close_IsRefusedWhileAnAccountIsOpen()
    {
        var firm = await FirmAsync("fund-close-open");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);
        await FundHttp.InsertAccountAsync(fundId, "NZD", AccountStatus.Closed);
        await FundHttp.InsertAccountAsync(fundId, "USD");

        await FundHttp.ShouldRefuseAsync(
            await FundHttp.SetOpenAsync(firm.AdminToken, fundId, open: false), string.Empty, "Close the accounts of the fund first.");

        (await FundHttp.GetAsync(firm.AdminToken, fundId)).GetProperty("status").GetString().ShouldBe("Open");
    }

    [Test]
    public async Task CloseAndReopen_AreIdempotent_AndAClosedFundIsNotChanged()
    {
        var firm = await FirmAsync("fund-close");
        var fundId = await FundHttp.OpenAsync(firm.AdminToken);

        (await FundHttp.SetOpenAsync(firm.AdminToken, fundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var closed = await FundHttp.GetAsync(firm.AdminToken, fundId);
        closed.GetProperty("status").GetString().ShouldBe("Closed");
        closed.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        var rowVersion = closed.GetProperty("rowVersion").GetString()!;
        (await FundHttp.SetOpenAsync(firm.AdminToken, fundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FundHttp.RowVersionAsync(firm.AdminToken, fundId)).ShouldBe(rowVersion);

        await FundHttp.ShouldRefuseAsync(
            await ChangeAsync(firm, fundId, "North Growth Fund", FundHttp.StartDate, rowVersion), string.Empty, "The fund is closed.");

        (await FundHttp.SetOpenAsync(firm.AdminToken, fundId, open: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FundHttp.GetAsync(firm.AdminToken, fundId)).GetProperty("status").GetString().ShouldBe("Open");
        foreach (var action in new[] { "close", "reopen" })
        {
            var stale = await TenantHttp.Send(
                HttpMethod.Post, $"{FundHttp.Path}/{fundId}/{action}", firm.AdminToken, new { rowVersion });
            (await FundHttp.JsonAsync(stale, HttpStatusCode.Conflict)).GetProperty("code").GetString().ShouldBe("stale_row_version");
        }
    }

    [Test]
    public async Task List_IsSortedByName_HasTheAccounts_AndFiltersTheOpenOnes()
    {
        var firm = await FirmAsync("fund-list");
        var growth = await FundHttp.OpenAsync(firm.AdminToken, "Growth");
        var balanced = await FundHttp.OpenAsync(firm.AdminToken, "Balanced");
        await FundHttp.OpenAsync(firm.AdminToken, "Income");
        await FundHttp.InsertAccountAsync(balanced, "USD");
        await FundHttp.InsertAccountAsync(balanced, "NZD", AccountStatus.Closed);
        (await FundHttp.SetOpenAsync(firm.AdminToken, growth, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var all = await ListAsync(firm.AdminToken);
        Names(all).ShouldBe(["Balanced", "Growth", "Income"]);
        all.GetProperty("totalCount").GetInt32().ShouldBe(3);
        var first = all.GetProperty("items")[0];
        first.GetProperty("accounts").EnumerateArray()
            .Select(row => (row.GetProperty("currency").GetString(), row.GetProperty("name").GetString(), row.GetProperty("status").GetString()))
            .ShouldBe([("NZD", "Balanced NZD", "Closed"), ("USD", "Balanced USD", "Open")]);
        first.TryGetProperty("bankAccounts", out _).ShouldBeFalse();
        first.TryGetProperty("safekeepingAccounts", out _).ShouldBeFalse();

        Names(await ListAsync(firm.AdminToken, "?enabledOnly=true")).ShouldBe(["Balanced", "Income"]);
        Names(await ListAsync(firm.AdminToken, "?enabledOnly=false")).ShouldBe(["Balanced", "Growth", "Income"]);
        Names(await ListAsync(firm.AdminToken, "?page=2&pageSize=2")).ShouldBe(["Income"]);
        (await TenantHttp.Send(HttpMethod.Get, $"{FundHttp.Path}?enabledOnly=yes", firm.AdminToken))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FundHttp.GetAsync(firm.AdminToken, balanced)).GetProperty("accounts").GetArrayLength().ShouldBe(2);
    }

    private static async Task<Firm> FirmAsync(string code)
    {
        var tenant = await TestApp.CreateTenantAsync(code, code);
        var admin = await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess", $"tess@{code}", "Password1!", tenant.Id);
        return new Firm(tenant, (await TestApp.IssueAccessTokenAsync(admin)).AccessToken);
    }

    private static Task<HttpResponseMessage> OpenAsync(Firm firm, string name) =>
        TenantHttp.Send(HttpMethod.Post, FundHttp.Path, firm.AdminToken, FundHttp.Body(name));

    private static Task<HttpResponseMessage> ChangeAsync(Firm firm, Guid fundId, string name, DateOnly startDate, string rowVersion) =>
        TenantHttp.Send(HttpMethod.Put, $"{FundHttp.Path}/{fundId}", firm.AdminToken, new { name, startDate, rowVersion });

    private static async Task<JsonElement> ListAsync(string token, string query = "") =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, FundHttp.Path + query, token), HttpStatusCode.OK);

    private static string?[] Names(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(row => row.GetProperty("name").GetString())];

    private static IEnumerable<(HttpMethod Method, string Route, object? Body)> Routes(Guid fundId, string rowVersion = "AAAAAAAAB9E=") =>
    [
        (HttpMethod.Get, FundHttp.Path, null),
        (HttpMethod.Get, $"{FundHttp.Path}/{fundId}", null),
        (HttpMethod.Post, FundHttp.Path, FundHttp.Body("Another Fund")),
        (HttpMethod.Put, $"{FundHttp.Path}/{fundId}", new { name = "Another Fund", startDate = FundHttp.StartDate, rowVersion }),
        (HttpMethod.Post, $"{FundHttp.Path}/{fundId}/close", new { rowVersion }),
        (HttpMethod.Post, $"{FundHttp.Path}/{fundId}/reopen", new { rowVersion }),
        (HttpMethod.Post, $"{FundHttp.Path}/{fundId}/accounts", new { currency = "USD" })
    ];

    private sealed record Firm(Tenant Tenant, string AdminToken);
}
