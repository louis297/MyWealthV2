using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advisory-fee-accrual §9.1: TestSeed gives the demo tenant an NZD and a USD advisory fee schedule from
/// 2026-01-01, written once as rows, and seeds no accrual, run or accrued-through date.</summary>
[Parallelizable]
public class TestSeedAdvisoryFeeTests
{
    private static readonly DateOnly FirstDay = new(2026, 1, 1);

    [Test]
    public async Task SeedTwice_GivesTheDemoTenantOneNzdAndOneUsdSchedule_From20260101()
    {
        await using var db = OpenDb();
        var (tenant, _, _) = await EnsureDemoAsync(db);

        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await SchedulesAsync(db, tenant.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await SchedulesAsync(db, tenant.Id);

        first.Select(row => row.Currency).ShouldBe(["NZD", "USD"]);
        second.Select(row => row.PublicId).ShouldBe(first.Select(row => row.PublicId));
        foreach (var schedule in first)
        {
            schedule.EffectiveFrom.ShouldBe(FirstDay);
            schedule.CreatedBy.ShouldBe(TestSeed.CreatedBy);
            schedule.BandRows.OrderBy(band => band.FromAmount).Select(band => (band.FromAmount, band.RatePercent))
                .ShouldBe([(0m, 1m), (500000m, 0.75m)]);
        }
    }

    [Test]
    public async Task Seed_StoresNoAccrual_RunOrAccruedThroughDate()
    {
        await using var db = OpenDb();
        var (tenant, _, _) = await EnsureDemoAsync(db);

        await TestSeed.SeedAsync(db, CancellationToken.None);

        (await db.AdvisoryFeeRuns.AsNoTracking().CountAsync(row => row.TenantId == tenant.Id)).ShouldBe(0);
        (await db.AdvisoryFeeAccruals.AsNoTracking().CountAsync(row => row.TenantId == tenant.Id)).ShouldBe(0);
        (await db.Accounts.AsNoTracking().CountAsync(row => row.TenantId == tenant.Id && row.AdvisoryFeeAccruedThrough != null))
            .ShouldBe(0);
    }

    private static Task<List<AdvisoryFeeSchedule>> SchedulesAsync(ApplicationDbContext db, int tenantId) =>
        db.AdvisoryFeeSchedules.AsNoTracking().Include(row => row.BandRows)
            .Where(row => row.TenantId == tenantId).OrderBy(row => row.Currency).ToListAsync();

    private static async Task<(Tenant Tenant, User Admin, User Customer)> EnsureDemoAsync(ApplicationDbContext db)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);
        if (tenant is null)
        {
            tenant = Tenant.Create(DevelopmentIdentitySeeder.DemoTenantName, DevelopmentIdentitySeeder.DemoTenantCode,
                Currency.Create("NZD", "New Zealand Dollar", 2));
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
        }

        var admin = await EnsurePersonAsync(db, tenant, UserRole.TenantAdmin, "Demo Admin", DevelopmentIdentitySeeder.TenantAdminEmail);
        var adviser = await EnsurePersonAsync(db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        var customer = await EnsurePersonAsync(db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        return (tenant, admin, customer);
    }

    private static async Task<User> EnsurePersonAsync(
        ApplicationDbContext db,
        Tenant tenant,
        UserRole role,
        string name,
        string email,
        int? adviserId = null)
    {
        var existing = await db.DomainUsers.SingleOrDefaultAsync(row => row.TenantId == tenant.Id && row.Email == email);
        if (existing is not null)
        {
            return existing;
        }

        var publicId = Guid.NewGuid();
        var identity = new ApplicationUser { UserName = publicId.ToString(), Email = email, EmailConfirmed = true, TenantId = tenant.Id };
        db.Users.Add(identity);
        await db.SaveChangesAsync();
        var person = User.Create(role, name, email, identity.Id, tenant.Id, adviserId, publicId: publicId);
        db.DomainUsers.Add(person);
        await db.SaveChangesAsync();
        return person;
    }

    private static ApplicationDbContext OpenDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(SchemaDatabaseSetup.ConnectionString).Options);
}
