using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-seed-fund-tax R4 to R23: the tax, a pricing error, the fund update and the limits of the seeded fund. A whole run reads the clock,
// so each check holds on every run day and names no date and no amount; the calendar cases are the unit tests of the plan.
internal static class RichSeedFundTaxChecks
{
    // R4, R5.
    internal static async Task Run_AddsTwentyCustomers_EachWithAnApprovedRecord_AndOneAccountOfTheFund()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantAdmin = await db.DomainUsers.AsNoTracking().SingleAsync(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);
        var adviser = await db.DomainUsers.AsNoTracking()
            .SingleAsync(person => person.Email == RichSeedRunner.MarkerEmail && person.TenantId == tenantAdmin.TenantId);
        var people = await db.DomainUsers.AsNoTracking()
            .Where(person => person.Email.StartsWith("rich-investor-")).OrderBy(person => person.Email).ToListAsync();

        people.Select(person => (person.Email, person.Name, person.Role, person.Status, person.AdviserId, person.CreatedBy)).ShouldBe<(string, string, UserRole, UserStatus, int?, string?)>(
            RichSeedFundTaxPlan.Investors.Select(row =>
                (row.Customer.Email, row.Customer.Name, UserRole.Customer, UserStatus.Active, (int?)adviser.Id, (string?)tenantAdmin.IdentityUserId)));

        var ids = people.Select(person => person.Id).ToList();
        var records = await db.DueDiligenceRecords.AsNoTracking()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Where(row => ids.Contains(row.CustomerId)).ToListAsync();
        records.Select(row => row.CustomerId).ShouldBe(ids, ignoreOrder: true);
        foreach (var record in records)
        {
            record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
            record.Submissions.Count.ShouldBe(1);
            var approved = record.ApprovedSubmission!;
            (approved.SubmittedByUserId, approved.DecidedByUserId, approved.Level, approved.RiskRatingBand)
                .ShouldBe(((int?)adviser.Id, (int?)tenantAdmin.Id, DueDiligenceLevel.Standard, (RiskBand?)RiskBand.Low));
            var party = record.Parties.Single().Id;
            (await db.IdentityDocuments.AsNoTracking().Where(row => row.PartyId == party).Select(row => row.Type).ToListAsync())
                .ShouldBe([IdentityDocumentType.Passport]);
            (await db.IdentityVerifications.AsNoTracking().CountAsync(row => row.PartyId == party)).ShouldBe(1);
            // Beside the screening that the platform asks the provider for.
            var search = (await db.DueDiligenceScreenings.AsNoTracking()
                .Where(row => row.RecordId == record.Id && row.Kind == ScreeningKind.OwnSearch).ToListAsync()).ShouldHaveSingleItem();
            (search.Searched, search.Covers(approved.ParticularsOf(record.CustomerParty))).ShouldBe((RichSeedDueDiligence.OwnSearchText, true));
            (await db.ScreeningHits.AnyAsync(row => row.RecordId == record.Id)).ShouldBeFalse();
        }

        // One account each, of the fund only, and no other part of the seed.
        var accounts = await db.Accounts.AsNoTracking().Where(row => row.CustomerId != null && ids.Contains(row.CustomerId.Value)).ToListAsync();
        accounts.Select(row => row.CustomerId!.Value).ShouldBe(ids, ignoreOrder: true);
        accounts.ShouldAllBe(row => row.Name == "Fund savings account" && row.CustodyMode == CustodyMode.Custodial && row.Status == AccountStatus.Open);
        var accountIds = accounts.Select(row => row.Id).ToList();
        (await db.AccountPortfolioAssignments.AnyAsync(row => accountIds.Contains(row.AccountId))).ShouldBeFalse();
        (await db.Withdrawals.AnyAsync(row => accountIds.Contains(row.AccountId))).ShouldBeFalse();
        (await db.NominatedBankAccounts.AnyAsync(row => ids.Contains(row.CustomerId))).ShouldBeFalse();
        (await db.DealingInstructions.CountAsync(row => accountIds.Contains(row.AccountId))).ShouldBe(20);
        (await db.DueDiligenceReviewReasons.AnyAsync(row => db.DueDiligenceRecords.Any(record => record.Id == row.RecordId && ids.Contains(record.CustomerId))))
            .ShouldBeFalse();
        (await db.MonitoringAlerts.AnyAsync(row => ids.Contains(row.CustomerId))).ShouldBeFalse();
        (await db.AdviceRecords.AnyAsync(row => ids.Contains(row.CustomerId))).ShouldBeFalse();
        (await db.CustomerRestrictions.AnyAsync(row => ids.Contains(row.CustomerId))).ShouldBeFalse();
    }

    // R6: a Customer is one investor over every account.
    internal static async Task Run_GivesTheFundTwentyInvestorsOrMore_AndNoneAboveTwentyPercent()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var held = await db.UnitRegisterLines.AsNoTracking().Where(row => row.ManagedFundId == fund.Id)
            .Join(db.Accounts, line => line.AccountId, account => account.Id, (line, account) => new { account.CustomerId, line.AccountId, line.Units })
            .ToListAsync();

        held.Select(row => row.AccountId).Distinct().Count().ShouldBe(25);
        var investors = held.GroupBy(row => row.CustomerId, row => row.Units).Select(units => units.Sum()).ToList();
        investors.Count.ShouldBeGreaterThanOrEqualTo(23);
        investors.ShouldAllBe(units => units > 0m && units * 100m < PieRequirements.MaximumInvestorInterestPercent * held.Sum(row => row.Units));
    }

    private static Task<ManagedFund> FundAsync(ApplicationDbContext db) =>
        db.ManagedFunds.AsNoTracking().SingleAsync(row => row.Name == RichSeedManagedFund.Name);
}
