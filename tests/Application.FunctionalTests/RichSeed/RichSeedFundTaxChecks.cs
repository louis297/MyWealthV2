using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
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

    // R7, R8: a row, as the command would have stored it on the set-up day of the fund; the number of the fund after it.
    internal static async Task Run_StatesTheTaxSettingsOnTheSetUpDay_FromTheStartDay()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        (await db.FundTaxSettings.CountAsync(row => row.ManagedFundId == fund.Id)).ShouldBe(1);

        var settings = await AsTenantAdminAsync(new GetFundTaxSettingsQuery(fund.PublicId));

        (settings.State, settings.MultiRatePieFrom, settings.MultiRatePieTo, settings.Ended, settings.WaitingFor)
            .ShouldBe(("InEffect", fund.StartDate, null, false, null));
        settings.StatedBy.Id.ShouldBe((await TenantAdminAsync(db)).PublicId);
        var rate = await db.ManagementFeeRates.AsNoTracking().SingleAsync(row => row.ManagedFundId == fund.Id && row.EffectiveFrom == fund.StartDate);
        settings.StatedAt.ShouldBe(rate.Created);
        DateOnly.FromDateTime(settings.StatedAt.UtcDateTime).ShouldBe(fund.StartDate.AddDays(-7));
        settings.IrdNumber.ShouldBe(RichSeedFundTaxPlan.FundIrdNumber);
    }

    // R9, R10.
    internal static async Task Run_StoresTheTaxDetailsOfTheUnitHolders_ByTheirAdviser()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var people = await db.DomainUsers.AsNoTracking()
            .Where(person => person.Email.StartsWith("rich-investor-") || person.Email.StartsWith("rich-customer-"))
            .ToDictionaryAsync(person => person.Email);
        var profiles = await db.CustomerTaxProfiles.AsNoTracking().ToDictionaryAsync(row => row.UserId);
        var notices = (await db.InvestorRateNotices.AsNoTracking().OrderBy(row => row.NotifiedOn).ToListAsync()).ToLookup(row => row.UserId);
        foreach (var investor in RichSeedFundTaxPlan.Investors)
        {
            var person = people[investor.Customer.Email];
            var (profile, planned) = (profiles.GetValueOrDefault(person.Id).ShouldNotBeNull(person.Email), investor.Customer.TaxProfile!);
            (profile.TaxResidency, profile.IrdNumberHeld, profile.RwtRatePercent, profile.IrdNumber, profile.UpdatedByUserId)
                .ShouldBe((planned.Residency, planned.IrdNumberHeld, null, IrdNumber.TryParse(investor.IrdNumber), person.AdviserId!.Value), person.Email);
            profile.IrdNumberStoredByUserId.ShouldBe(investor.IrdNumber is null ? null : person.AdviserId, person.Email);
            notices[person.Id].Select(row => (new PlannedRateNotice(row.RatePercent, row.NotifiedOn), row.RecordedByUserId))
                .ShouldBe(RichSeedFundTaxPlan.NoticesOf(investor, fund.StartDate, RunDay).Select(row => (row, person.AdviserId!.Value)), person.Email);
        }

        // R10: the one Customer of rich-demo-seed R10 with a number and a notice, who holds units at every scale.
        var signsIn = people["rich-customer-02@localhost"];
        people.Values.Where(person => person.Email.StartsWith("rich-customer-") && (notices[person.Id].Any() || profiles.GetValueOrDefault(person.Id)?.IrdNumber != null))
            .Select(person => person.Email).ShouldBe([signsIn.Email]);
        (profiles[signsIn.Id].IrdNumber!.Masked(), profiles[signsIn.Id].IrdNumberStoredByUserId).ShouldBe(("****1850", signsIn.AdviserId));
        notices[signsIn.Id].Select(row => (row.RatePercent, row.NotifiedOn, row.RecordedByUserId))
            .ShouldBe([(17.5m, fund.StartDate.AddDays(-10), signsIn.AdviserId!.Value)]);

        // R8 of fund-tax: of the twenty, the two whose number the firm does not hold are overdue.
        var holders = await AsTenantAdminAsync(new GetUnitHolderTaxDetailsQuery(fund.PublicId, PageSize: 100));
        holders.TotalCount.ShouldBe(25);
        var twenty = RichSeedFundTaxPlan.Investors.ToDictionary(row => people[row.Customer.Email].PublicId, row => row.Customer.Email);
        holders.Items.Where(row => row.IrdNumberOverdue && twenty.ContainsKey(row.CustomerId)).Select(row => twenty[row.CustomerId])
            .ShouldBe(["rich-investor-18@localhost", "rich-investor-19@localhost"], ignoreOrder: true);
        holders.Items.ShouldContain(row => row.CustomerId == signsIn.PublicId && row.FundTaxRate.RatePercent == 17.5m && row.FundTaxRate.Basis == "Notified");
    }

    private static DateOnly RunDay => DateOnly.FromDateTime(DateTime.UtcNow);

    private static Task<User> TenantAdminAsync(ApplicationDbContext db) =>
        db.DomainUsers.AsNoTracking().SingleAsync(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);

    /// <summary>What the demo TenantAdmin reads.</summary>
    private static async Task<T> AsTenantAdminAsync<T>(IRequest<T> query)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var tenantAdmin = await TenantAdminAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        return await FunctionalTestSetup.WebApiServices.GetRequiredService<IRichSeedActor>().SendAsync(tenantAdmin.PublicId, query, CancellationToken.None);
    }

    // R11: the first row of the fund, which holds from its first day, so that the check of every day has three ranges.
    internal static async Task Run_StatesATargetMixWithThreeRanges_ThatHoldsFromTheFirstDay()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var mix = (await db.FundTargetInvestmentMixes.AsNoTracking().Include(row => row.Rows).Where(row => row.ManagedFundId == fund.Id).ToListAsync())
            .ShouldHaveSingleItem();

        (mix.EffectiveFrom, mix.CreatedByUserId).ShouldBe((null, (await TenantAdminAsync(db)).Id));
        mix.Rows.Select(row => new TargetMixRowInput(row.Category, row.Percent, row.Min, row.Max)).ShouldBe(RichSeedFundTaxPlan.TargetMix, ignoreOrder: true);
        var firstRun = await db.ValuationRuns.AsNoTracking().Where(row => row.TenantId == fund.TenantId).MinAsync(row => row.StartedAt);
        mix.CreatedAt.ShouldBeLessThan(firstRun);
    }

    private static Task<ManagedFund> FundAsync(ApplicationDbContext db) =>
        db.ManagedFunds.AsNoTracking().SingleAsync(row => row.Name == RichSeedManagedFund.Name);
}
