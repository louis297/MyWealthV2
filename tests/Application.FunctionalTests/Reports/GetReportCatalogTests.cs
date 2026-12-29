using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports;

[Parallelizable]
public class GetReportCatalogTests : TestBase
{
    private static readonly Guid CustomerTransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    private static readonly Guid AdviserBalancesId = Guid.Parse("5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22");

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await TenantHttp.Send(HttpMethod.Get, "/reports/catalog", accessToken: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task OtherRoles_Return403()
    {
        var tenant = await TestApp.CreateTenantAsync("Firm Catalog List", "firm-catalog-list");
        var adviser = await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Ann", "ann@firm-catalog-list", "Password1!", tenant.Id);
        await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Tess", "tess@firm-catalog-list", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Cee", "cee@firm-catalog-list", "Password1!", tenant.Id, adviser.Id);

        var admin = await FunctionalTestSetup.Oidc.SignInAsync(
            "tess@firm-catalog-list", "Password1!", "firm-catalog-list");
        var adviserTokens = await FunctionalTestSetup.Oidc.SignInAsync(
            "ann@firm-catalog-list", "Password1!", "firm-catalog-list");
        var customerTokens = await TestApp.IssueAccessTokenAsync(customer);

        (await TenantHttp.Send(HttpMethod.Get, "/reports/catalog", admin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantHttp.Send(HttpMethod.Get, "/reports/catalog", adviserTokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantHttp.Send(HttpMethod.Get, "/reports/catalog", customerTokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task SystemAdmin_ListsEveryCatalogRow_IncludingInactive_WithoutGranted()
    {
        var tokens = await TenantHttp.SignInSystemAdmin();
        await SetCatalogActiveAsync(CustomerTransactionsId, active: false);

        try
        {
            var response = await TenantHttp.Send(HttpMethod.Get, "/reports/catalog", tokens.AccessToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var items = json.RootElement.EnumerateArray().ToList();
            items.Select(item => item.GetProperty("code").GetString())
                .ShouldBe(["adviser-balances", "bank-reconciliation", "custodian-reconciliation", "customer-advice-document", "customer-fif", "customer-fund-exit-notice", "customer-fund-tax-statement", "customer-income-summary", "customer-performance", "customer-pricing-error-notice", "customer-statement", "customer-trade-confirmation", "customer-transactions", "customer-unit-confirmation", "due-diligence-register", "fee-income", "funds-under-management", "fund-tax-return-report", "fund-update", "limit-breach-report", "pricing-error-report"]);

            var adviser = items[0];
            adviser.GetProperty("id").GetGuid().ShouldBe(AdviserBalancesId);
            adviser.GetProperty("name").GetString().ShouldBe("Adviser Balances Report");
            adviser.GetProperty("function").GetString()
                .ShouldBe("Point-in-time cash and holding lines for an adviser's customers.");
            adviser.GetProperty("scope").GetString().ShouldBe("Book");
            adviser.GetProperty("isActive").GetBoolean().ShouldBeTrue();
            adviser.GetProperty("allowedTriggers").EnumerateArray().Select(trigger => trigger.GetString())
                .ShouldBe(["manual", "scheduled"]);
            adviser.TryGetProperty("granted", out _).ShouldBeFalse();

            var bank = items[1];
            bank.GetProperty("scope").GetString().ShouldBe("Tenant");
            bank.GetProperty("name").GetString().ShouldBe("Bank reconciliation");

            // Custodian-reconciliation-report R1: scope Tenant, manual and scheduled.
            var custodian = items[2];
            custodian.GetProperty("id").GetGuid().ShouldBe(Guid.Parse("8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb"));
            custodian.GetProperty("name").GetString().ShouldBe("Custodian Reconciliation Report");
            custodian.GetProperty("function").GetString().ShouldBe(
                "One stored custodian reconciliation of a safekeeping account: the custodian's position and the platform's quantity in each instrument, and what explains each difference.");
            custodian.GetProperty("scope").GetString().ShouldBe("Tenant");
            custodian.GetProperty("isActive").GetBoolean().ShouldBeTrue();
            custodian.GetProperty("allowedTriggers").EnumerateArray().Select(trigger => trigger.GetString())
                .ShouldBe(["manual", "scheduled"]);

            var fif = items[4];
            fif.GetProperty("id").GetGuid().ShouldBe(Guid.Parse("7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44"));
            fif.GetProperty("name").GetString().ShouldBe("FIF Report");
            fif.GetProperty("scope").GetString().ShouldBe("Customer");
            fif.GetProperty("isActive").GetBoolean().ShouldBeTrue();
            fif.GetProperty("allowedTriggers").EnumerateArray().Select(trigger => trigger.GetString())
                .ShouldBe(["manual"]);

            var income = items[7];
            income.GetProperty("id").GetGuid().ShouldBe(Guid.Parse("4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55"));
            income.GetProperty("name").GetString().ShouldBe("Tax Year Income Summary");
            income.GetProperty("function").GetString().ShouldBe(
                "Dividends and interest paid to one customer in one New Zealand tax year, in New Zealand dollars, with the tax taken from them and the imputation credits.");
            income.GetProperty("scope").GetString().ShouldBe("Customer");
            income.GetProperty("isActive").GetBoolean().ShouldBeTrue();
            income.GetProperty("allowedTriggers").EnumerateArray().Select(trigger => trigger.GetString())
                .ShouldBe(["manual"]);

            // Performance-report R6; report-schedule-period R13: manual and scheduled.
            var performance = items[8];
            performance.GetProperty("id").GetGuid().ShouldBe(Guid.Parse("2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66"));
            performance.GetProperty("name").GetString().ShouldBe("Performance Report");
            performance.GetProperty("function").GetString().ShouldBe(
                "The returns of one customer over a period of days: the time-weighted and the money-weighted return of the accounts held on the platform, together and one by one, after and before the advisory fee, with charts.");
            performance.GetProperty("scope").GetString().ShouldBe("Customer");
            performance.GetProperty("isActive").GetBoolean().ShouldBeTrue();
            performance.GetProperty("allowedTriggers").EnumerateArray().Select(trigger => trigger.GetString())
                .ShouldBe(["manual", "scheduled"]);

            // Customer-statement R1: manual and scheduled.
            var statement = items[10];
            statement.GetProperty("id").GetGuid().ShouldBe(Guid.Parse("9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77"));
            statement.GetProperty("name").GetString().ShouldBe("Customer Statement");
            statement.GetProperty("function").GetString().ShouldBe(
                "What the firm held for one customer on the platform at the end of a period and everything that happened in it: the value at the start and the end, the holdings and the cash, every entry with its source, the income, the tax and the fees.");
            statement.GetProperty("scope").GetString().ShouldBe("Customer");
            statement.GetProperty("isActive").GetBoolean().ShouldBeTrue();
            statement.GetProperty("allowedTriggers").EnumerateArray().Select(trigger => trigger.GetString())
                .ShouldBe(["manual", "scheduled"]);

            var customer = items[12];
            customer.GetProperty("id").GetGuid().ShouldBe(CustomerTransactionsId);
            customer.GetProperty("isActive").GetBoolean().ShouldBeFalse();
            customer.GetProperty("scope").GetString().ShouldBe("Customer");
            customer.TryGetProperty("granted", out _).ShouldBeFalse();
        }
        finally
        {
            await SetCatalogActiveAsync(CustomerTransactionsId, active: true);
        }
    }

    private static async Task SetCatalogActiveAsync(Guid reportPublicId, bool active)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Reports] SET [IsActive] = {active} WHERE [PublicId] = {reportPublicId}");
    }
}
