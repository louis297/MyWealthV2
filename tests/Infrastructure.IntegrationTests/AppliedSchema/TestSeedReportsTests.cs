using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

[Parallelizable]
public class TestSeedReportsTests
{
    [Test]
    public async Task Seed_GrantsTwentyOneReportsToDemoTenantAndIsIdempotent()
    {
        await using var db = OpenDb();
        await EnsureDemoTenantAsync(db);
        await EnsureTenantAsync(db, "Reports Other Advisory", "reports-other");
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await LoadGrantsAsync(db, DevelopmentIdentitySeeder.DemoTenantCode);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await LoadGrantsAsync(db, DevelopmentIdentitySeeder.DemoTenantCode);

        first.Select(row => row.Code).ShouldBe(["adviser-balances", "bank-reconciliation", "custodian-reconciliation", "customer-advice-document", "customer-fif", "customer-fund-exit-notice", "customer-fund-tax-statement", "customer-income-summary", "customer-performance", "customer-pricing-error-notice", "customer-statement", "customer-trade-confirmation", "customer-transactions", "customer-unit-confirmation", "due-diligence-register", "fee-income", "funds-under-management", "fund-tax-return-report", "fund-update", "limit-breach-report", "pricing-error-report"]);
        second.Select(row => row.Id).ShouldBe(first.Select(row => row.Id));
        (await LoadGrantsAsync(db, "reports-other")).ShouldBeEmpty();
    }

    // Customer-statement R37: TestSeed sets the firm details of the demo tenant, and of no other.
    [Test]
    public async Task Seed_SetsTheFirmDetailsOfTheDemoTenant()
    {
        await using var db = OpenDb();
        await EnsureDemoTenantAsync(db);
        await EnsureTenantAsync(db, "Firm Details Other Advisory", "firm-details-other");

        await TestSeed.SeedAsync(db, CancellationToken.None);

        (await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode)).FirmDetails
            .ShouldBe(new FirmDetails(
                null,
                "1 Example Street\nWellington 6011\nNew Zealand",
                "Questions about this document: statements@demo.example",
                "Demo firm. Not a real provider."));
        (await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == "firm-details-other")).FirmDetails.ShouldBe(FirmDetails.None);
    }

    private static async Task EnsureDemoTenantAsync(ApplicationDbContext db)
    {
        await EnsureTenantAsync(
            db,
            DevelopmentIdentitySeeder.DemoTenantName,
            DevelopmentIdentitySeeder.DemoTenantCode);
    }

    private static async Task EnsureTenantAsync(ApplicationDbContext db, string name, string code)
    {
        if (await db.Tenants.AnyAsync(row => row.Code == code))
        {
            return;
        }

        db.Tenants.Add(Tenant.Create(name, code, Currency.Create("NZD", "New Zealand Dollar", 2)));
        await db.SaveChangesAsync();
    }

    private static async Task<List<GrantRow>> LoadGrantsAsync(ApplicationDbContext db, string tenantCode)
    {
        var tenant = await db.Tenants.SingleAsync(row => row.Code == tenantCode);
        return await (
            from grant in db.TenantReports.AsNoTracking()
            join report in db.Reports.AsNoTracking() on grant.ReportId equals report.Id
            where grant.TenantId == tenant.Id
            orderby report.Code
            select new GrantRow(grant.Id, report.Code)
        ).ToListAsync();
    }

    private static ApplicationDbContext OpenDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(SchemaDatabaseSetup.ConnectionString)
            .Options;
        return new ApplicationDbContext(options);
    }

    private sealed record GrantRow(int Id, string Code);
}
