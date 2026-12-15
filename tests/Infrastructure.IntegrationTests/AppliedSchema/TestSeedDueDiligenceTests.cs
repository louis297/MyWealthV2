using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-decision §9.1: TestSeed gives the demo Customer an approved due diligence record: invented
/// particulars, a passport as fields with no copy, a verification by the Adviser, submitted by the Adviser and approved
/// by the TenantAdmin with the rating Low. Idempotent on the Customer having a record.</summary>
[Parallelizable]
public class TestSeedDueDiligenceTests
{
    [Test]
    public async Task SeedTwice_GivesTheDemoCustomerOneApprovedRecord()
    {
        await using var db = OpenDb();
        var tenant = await EnsureTenantAsync(db, DevelopmentIdentitySeeder.DemoTenantCode, DevelopmentIdentitySeeder.DemoTenantName);
        var admin = await EnsurePersonAsync(db, tenant, UserRole.TenantAdmin, "Demo Admin", DevelopmentIdentitySeeder.TenantAdminEmail);
        var adviser = await EnsurePersonAsync(db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        var customer = await EnsurePersonAsync(db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);

        await TestSeed.SeedAsync(db, CancellationToken.None);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var record = await db.DueDiligenceRecords.AsNoTracking()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(row => row.Particulars)
            .Include(row => row.Submissions).ThenInclude(row => row.EntityParticulars)
            .Include(row => row.Submissions).ThenInclude(row => row.RestsOn)
            .SingleAsync(row => row.CustomerId == customer.Id);
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        var approved = record.Submissions.ShouldHaveSingleItem();
        approved.SubmittedByUserId.ShouldBe(adviser.Id);
        approved.DecidedByUserId.ShouldBe(admin.Id);
        approved.RiskRating.ShouldBe(new RiskRating("Low", RiskBand.Low));
        approved.ParticularsOf(record.CustomerParty).DateOfBirth.ShouldNotBeNull();
        var verification = (await db.IdentityVerifications.AsNoTracking()
            .Where(row => row.PartyId == record.CustomerParty.Id).ToListAsync()).ShouldHaveSingleItem();
        verification.VerifiedByUserId.ShouldBe(adviser.Id);
        approved.RestsOn.ShouldHaveSingleItem().VerificationId.ShouldBe(verification.Id);
        var document = (await db.IdentityDocuments.AsNoTracking().Include(row => row.Files)
            .Where(row => row.PartyId == record.CustomerParty.Id).ToListAsync()).ShouldHaveSingleItem();
        document.Type.ShouldBe(IdentityDocumentType.Passport);
        document.Files.ShouldBeEmpty();
    }

    // Due-diligence-screening §9.1: the demo Customer gets one own search by the firm's TenantAdmin with no hit, so that
    // the data reads true; idempotent on the Customer having a screening.
    [Test]
    public async Task SeedTwice_GivesTheDemoCustomerOneOwnSearchWithNoHit_ByTheTenantAdmin()
    {
        await using var db = OpenDb();
        var tenant = await EnsureTenantAsync(db, DevelopmentIdentitySeeder.DemoTenantCode, DevelopmentIdentitySeeder.DemoTenantName);
        var admin = await EnsurePersonAsync(db, tenant, UserRole.TenantAdmin, "Demo Admin", DevelopmentIdentitySeeder.TenantAdminEmail);
        var adviser = await EnsurePersonAsync(db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        var customer = await EnsurePersonAsync(db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);

        await TestSeed.SeedAsync(db, CancellationToken.None);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var record = await db.DueDiligenceRecords.AsNoTracking()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(row => row.Particulars)
            .Include(row => row.Submissions).ThenInclude(row => row.EntityParticulars)
            .SingleAsync(row => row.CustomerId == customer.Id);
        var screening = (await db.DueDiligenceScreenings.AsNoTracking().Where(row => row.RecordId == record.Id).ToListAsync())
            .ShouldHaveSingleItem();
        (screening.Kind, screening.Status, screening.RequestedByUserId)
            .ShouldBe((ScreeningKind.OwnSearch, ScreeningStatus.Answered, (int?)admin.Id));
        screening.Searched.ShouldBe("Sample data: an invented search of invented lists.");
        screening.Covers(record.CurrentSubmission.ParticularsOf(record.CustomerParty)).ShouldBeTrue();
        (await db.ScreeningHits.AsNoTracking().CountAsync(row => row.RecordId == record.Id)).ShouldBe(0);
    }

    private static async Task<Tenant> EnsureTenantAsync(ApplicationDbContext db, string code, string name)
    {
        var existing = await db.Tenants.SingleOrDefaultAsync(row => row.Code == code);
        if (existing is not null)
        {
            return existing;
        }

        var tenant = Tenant.Create(name, code, Currency.Create("NZD", "New Zealand Dollar", 2));
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        return tenant;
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
