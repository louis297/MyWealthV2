using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Application.Valuations.Runs;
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
        var held = (await db.UnitRegisterLines.AsNoTracking().Where(row => row.ManagedFundId == fund.Id)
                .Join(db.Accounts, line => line.AccountId, account => account.Id, (line, account) => new { account.CustomerId, Line = line })
                .ToListAsync())
            .Select(row => new { row.CustomerId, row.Line.AccountId, Units = row.Line.SignedUnits })
            .ToList();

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

    // R13, R14: each is a record that only a run stores, one for every day from the start day.
    internal static async Task Run_StoresAnIncomeAnAttributionAndACheckOfTheLimits_ForEveryDayOfTheFund()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        (fund.IncomeThrough, fund.AttributedThrough, fund.LimitsCheckedThrough).ShouldBe((fund.ValuedThrough, fund.ValuedThrough, fund.DealtThrough));
        var days = Enumerable.Range(0, fund.ValuedThrough!.Value.DayNumber - fund.StartDate.DayNumber + 1).Select(fund.StartDate.AddDays).ToList();

        var incomes = await db.FundIncomes.AsNoTracking().Include(row => row.Lines).Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.Date).ToListAsync();
        incomes.Select(row => row.Date).ShouldBe(days);
        incomes.ShouldAllBe(row => row.Complete);
        var lines = incomes.SelectMany(row => row.Lines).ToList();
        lines.Select(row => (row.Kind, row.Status)).Distinct().ShouldBe(
        [
            (FundIncomeLineKind.Holding, FundIncomeLineStatus.Income),
            (FundIncomeLineKind.Disposal, FundIncomeLineStatus.NotIncome),
            (FundIncomeLineKind.ManagementFee, FundIncomeLineStatus.Deduction)
        ], ignoreOrder: true);

        // Nobody held a unit at the start of the first day.
        var attributions = await db.FundAttributions.AsNoTracking().Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.Date).ToListAsync();
        attributions.Select(row => (row.Date, row.LineCount)).ShouldBe(days.Select(day => (day, day == fund.StartDate ? 0 : 25)));

        var checks = await db.FundLimitChecks.AsNoTracking().Include(row => row.Lines).Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.Date).ToListAsync();
        checks.Select(row => row.Date).ShouldBe(days);
        checks.ShouldAllBe(row => row.Lines.Count == 5 && row.InvestorCount >= 23);
        checks.SelectMany(row => row.Lines).Where(row => row.Group == FundLimitGroup.PieRequirement).ShouldAllBe(row => row.Status == FundLimitStatus.Inside);
        // The fund has nothing on its first day, so its ranges cannot be checked.
        checks.Where(row => !row.Complete).Select(row => row.Date).ShouldBe([fund.StartDate]);
    }

    // R12, R15, R23: the first quarter of the fund is applied on every run day; the second when a pricing day follows it.
    internal static async Task Run_AppliesTheFirstQuarter_WithALineOfEachUnitHolder_AndLeavesItsPaymentDue()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var quarters = await QuartersAsync(db, fund);
        quarters.Select(row => row.To).ShouldBe(RichSeedFundTaxPlan.RunsThrough(RunDay).Where(FundUpdateQuarter.IsQuarterEnd));
        quarters[0].Status.ShouldBe(FundTaxQuarterStatus.Applied);
        quarters.ShouldAllBe(row => row.Status == FundTaxQuarterStatus.Applied || row.Status == FundTaxQuarterStatus.Ready);
        (await db.UnitPrices.AnyAsync(row => row.Status == UnitPriceStatus.Held)).ShouldBeFalse();

        var people = await db.DomainUsers.AsNoTracking().ToDictionaryAsync(person => person.Id);
        var profiles = await db.CustomerTaxProfiles.AsNoTracking().ToDictionaryAsync(row => row.UserId);
        var twenty = RichSeedFundTaxPlan.Investors.ToDictionary(row => row.Customer.Email);
        foreach (var quarter in quarters)
        {
            quarter.Complete.ShouldBeTrue();
            (quarter.Lines.Count, quarter.Lines.Select(line => line.AccountId).Distinct().Count())
                .ShouldBe(quarter.To == fund.StartDate ? (0, 0) : (25, 25));
            foreach (var line in quarter.Lines)
            {
                var person = people[line.CustomerUserId];
                (line.RatePercent, line.RateBasis).ShouldBe(twenty.TryGetValue(person.Email, out var investor)
                    ? RateOf(investor, fund.StartDate, quarter.To)
                    : person.Email == "rich-customer-02@localhost"
                        ? (17.5m, InvestorRateBasis.Notified)
                        : WithoutNotice(profiles.GetValueOrDefault(person.Id)), person.Email);
            }
        }

        foreach (var quarter in quarters.Where(row => row.Status == FundTaxQuarterStatus.Applied))
        {
            // The first pricing day after the quarter.
            var next = quarter.To.AddDays(1);
            quarter.AppliedDay.ShouldBe(next.DayOfWeek switch { DayOfWeek.Saturday => next.AddDays(2), DayOfWeek.Sunday => next.AddDays(1), _ => next });
            (quarter.PaymentStatus, quarter.PaymentStatementLineId)
                .ShouldBe((quarter.TaxPayable == 0m ? FundTaxPaymentStatus.None : FundTaxPaymentStatus.Due, null));
            quarter.Lines.ShouldAllBe(line => line.Outcome != FundTaxLineOutcome.ZeroRated && line.Outcome != FundTaxLineOutcome.Exited);
        }
    }

    // R19: the fund is owed its first money, then holds it as cash, then buys.
    internal static async Task Run_OpensThreeBreachesInTheFirstDays_AndEndsEachWhenItIsBackInside()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var breaches = await db.FundLimitBreaches.AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.Source == LimitBreachSource.Measured).ToListAsync();

        breaches.ShouldAllBe(row => row.Group == FundLimitGroup.InvestmentPolicy && row.Kind == FundLimitKind.MixRange);
        breaches.Where(row => row.FirstDay <= fund.StartDate.AddDays(3)).Select(row => (row.Category, row.Status, row.EndReason)).ShouldBe(
        [
            (AssetCategory.AustralasianEquities, LimitBreachStatus.Ended, LimitBreachEndReason.BackInside),
            (AssetCategory.InternationalEquities, LimitBreachStatus.Ended, LimitBreachEndReason.BackInside),
            (AssetCategory.CashAndCashEquivalents, LimitBreachStatus.Ended, LimitBreachEndReason.BackInside)
        ], ignoreOrder: true);
    }

    // R22: what an applied quarter did is the same in every record that carries it.
    internal static async Task Run_CarriesTheTotalsOfAnAppliedQuarter_InItsLinesTheRegisterTheLedgerAndTheFundValuation()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var applied = (await QuartersAsync(db, fund)).Where(row => row.Status == FundTaxQuarterStatus.Applied).ToList();
        applied.ShouldNotBeEmpty();
        var unitId = await db.Instruments.Where(row => row.ManagedFundId == fund.Id).Select(row => row.Id).SingleAsync();
        foreach (var quarter in applied)
        {
            quarter.TaxPayable.ShouldBe(quarter.Lines.Sum(line => line.Amount!.Value));
            var moved = quarter.Lines.Where(line => line.Units > 0m).ToList();
            var ids = moved.Select(line => line.Id).ToList();
            var register = await db.UnitRegisterLines.AsNoTracking()
                .Where(row => row.FundTaxLineId != null && ids.Contains(row.FundTaxLineId.Value)).ToDictionaryAsync(row => row.FundTaxLineId!.Value);
            foreach (var line in moved)
            {
                var signed = line.Outcome == FundTaxLineOutcome.UnitsIssued ? line.Units!.Value : -line.Units!.Value;
                var entry = register[line.Id];
                (entry.AccountId, entry.Date, entry.SignedUnits, entry.TransactionId)
                    .ShouldBe((line.AccountId, quarter.AppliedDay!.Value, signed, line.TransactionId!.Value));
                var leg = await db.TransactionSecurityLegs.AsNoTracking().SingleAsync(row => row.TransactionId == entry.TransactionId);
                (leg.AccountId, leg.InstrumentId, leg.Quantity).ShouldBe((line.AccountId, unitId, signed));
            }

            (quarter.UnitsIssued - quarter.UnitsCancelled).ShouldBe(register.Values.Sum(row => row.SignedUnits));
            await ShouldOweFromTheDayAfterAsync(db, fund, quarter);
        }

        // What a unit holder has is what the register says.
        var units = (await db.UnitRegisterLines.AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync())
            .GroupBy(row => row.AccountId).Select(lines => (AccountId: lines.Key, Units: lines.Sum(line => line.SignedUnits)));
        (await db.Holdings.AsNoTracking().Where(row => row.InstrumentId == unitId).ToListAsync())
            .Select(row => (row.AccountId, row.Quantity)).ShouldBe(units, ignoreOrder: true);
    }

    // R22: a run finds nothing of the past left to store.
    internal static async Task AFurtherRunThroughTheSameDay_StoresNothingOfTheFund(string systemAdminEmail)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        fund.AttributedThrough.ShouldNotBeNull();
        var systemAdmin = await db.DomainUsers.AsNoTracking().SingleAsync(person => person.Email == systemAdminEmail);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == fund.TenantId);

        var id = await FunctionalTestSetup.WebApiServices.GetRequiredService<IRichSeedActor>().SendAsync(
            systemAdmin.PublicId,
            new StartValuationRunCommand { TenantId = tenant.PublicId, ThroughDate = fund.ValuedThrough!.Value.ToString("yyyy-MM-dd") },
            CancellationToken.None);

        var run = await db.ValuationRuns.AsNoTracking().SingleAsync(row => row.PublicId == id);
        (run.FundDaysValued, run.FundIncomeDays, run.FundAttributionDays, run.FundTaxQuartersWorkedOut, run.FundTaxLinesApplied).ShouldBe((0, 0, 0, 0, 0));
        (run.FundLimitChecks, run.FundLimitBreachesOpened, run.FundLimitBreachesEnded, run.PricingErrorsApplied, run.FundsFailed).ShouldBe((0, 0, 0, 0, 0));
    }

    /// <summary>R25: what a second run must not add to.</summary>
    internal static async Task<int[]> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return
        [
            await db.FundTaxSettings.CountAsync(), await db.CustomerTaxProfiles.CountAsync(), await db.InvestorRateNotices.CountAsync(),
            await db.FundTargetInvestmentMixes.CountAsync(), await db.FundTaxQuarters.CountAsync(), await db.FundUpdateSettings.CountAsync(),
            await db.InlandRevenueFiles.CountAsync(), await db.FundLimitBreaches.CountAsync(), await db.FundLimitBreachAssessments.CountAsync(),
            await db.PricingErrors.CountAsync(), await db.ReportExecutions.CountAsync()
        ];
    }

    /// <summary>R9: the rate of an investor in a quarter that ends on <paramref name="to"/>: that of the latest notice on or before it.</summary>
    private static (decimal, InvestorRateBasis) RateOf(PlannedFundInvestor investor, DateOnly start, DateOnly to) =>
        RichSeedFundTaxPlan.NoticesOf(investor, start, RunDay).Where(row => row.NotifiedOn <= to).Select(row => (decimal?)row.RatePercent).LastOrDefault() is { } rate
            ? (rate, InvestorRateBasis.Notified)
            : WithoutNotice(investor.Customer.TaxProfile!.Residency, investor.Customer.TaxProfile.IrdNumberHeld);

    private static (decimal, InvestorRateBasis) WithoutNotice(CustomerTaxProfile? profile) =>
        WithoutNotice(profile?.TaxResidency ?? TaxResidency.NewZealand, profile?.IrdNumberHeld ?? false);

    private static (decimal, InvestorRateBasis) WithoutNotice(TaxResidency residency, bool irdNumberHeld) =>
        (28m, residency == TaxResidency.Overseas ? InvestorRateBasis.NonResident
            : irdNumberHeld ? InvestorRateBasis.NotNotified : InvestorRateBasis.NoIrdNumber);

    /// <summary>Fund-tax R27: what the quarter owes, or is owed, is a line of each fund valuation from the day after it was applied.</summary>
    private static async Task ShouldOweFromTheDayAfterAsync(ApplicationDbContext db, ManagedFund fund, FundTaxQuarter quarter)
    {
        var valuations = await db.FundValuations.AsNoTracking().Include(row => row.Lines)
            .Where(row => row.ManagedFundId == fund.Id && row.Date >= quarter.AppliedDay).OrderBy(row => row.Date).ToListAsync();
        foreach (var valuation in valuations)
        {
            var owed = valuation.Lines.Where(line => line.FundTaxQuarterId == quarter.Id).Select(line => (line.Kind, line.Amount));
            owed.ShouldBe(
                valuation.Date == quarter.AppliedDay || quarter.TaxPayable == 0m ? []
                : quarter.TaxPayable > 0m ? [(FundValuationLineKind.TaxPayable, quarter.TaxPayable.Value)]
                : [(FundValuationLineKind.TaxReceivable, -quarter.TaxPayable!.Value)], valuation.Date.ToString("O"));
        }
    }

    private static Task<List<FundTaxQuarter>> QuartersAsync(ApplicationDbContext db, ManagedFund fund) =>
        db.FundTaxQuarters.AsNoTracking().Include(row => row.Lines).Where(row => row.ManagedFundId == fund.Id).OrderBy(row => row.To).ToListAsync();

    // R17, R18.
    internal static async Task Run_WritesTheFundUpdateSettings_AndMakesTheReturnOfTheLatestAppliedQuarter()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var tenantAdmin = await TenantAdminAsync(db);

        var settings = await AsTenantAdminAsync(new GetFundUpdateSettingsQuery(fund.PublicId));
        settings.UpdatedBy.ShouldNotBeNull();
        (settings.SchemeName, settings.RiskProfileUrl, settings.OfferRegisterUrl, settings.StatedRiskCategory, settings.PreparedUnderActStated, settings.UpdatedBy.Id)
            .ShouldBe(("Example Managed Investment Scheme", "https://example.com/risk-profile", "https://example.com/offer-register", null, false, tenantAdmin.PublicId));
        new[] { settings.Description, settings.CurrencyHedging, settings.Notes }.ShouldAllBe(text => text!.StartsWith("Sample data: "));
        settings.KeyPersonnel.ShouldBe(
        [
            new FundKeyPersonDto(
                "Example Person One", "Portfolio manager", fund.StartDate.AddDays(-400),
                new FundOtherPositionDto("Analyst", "Example Research Limited", 36, false)),
            new FundKeyPersonDto("Example Person Two", "Chief investment officer", fund.StartDate.AddDays(-900), null)
        ]);

        var latest = (await QuartersAsync(db, fund)).Last(row => row.Status == FundTaxQuarterStatus.Applied);
        var file = (await db.InlandRevenueFiles.AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync()).ShouldHaveSingleItem();
        (file.Kind, file.FundTaxQuarterId, file.PeriodEnd, file.MadeByUserId).ShouldBe((InlandRevenueFileKind.PeriodicReturn, latest.Id, latest.To, tenantAdmin.Id));
    }

    // R19.
    internal static async Task Run_AssessesTheCashBreachAsNotMaterial_AndLeavesARecordedMaterialBreachOpen()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var tenantAdmin = await TenantAdminAsync(db);
        var breaches = await db.FundLimitBreaches.AsNoTracking().Include(row => row.Assessments).Where(row => row.ManagedFundId == fund.Id).ToListAsync();

        var cash = breaches.Where(row => row.Source == LimitBreachSource.Measured && row.Category == AssetCategory.CashAndCashEquivalents).MinBy(row => row.FirstDay)
            .ShouldNotBeNull();
        var notMaterial = cash.Assessments.ShouldHaveSingleItem();
        (notMaterial.Outcome, notMaterial.AwareOn, notMaterial.AssessedByUserId).ShouldBe((LimitBreachOutcome.NotMaterial, cash.FirstDay, tenantAdmin.Id));
        breaches.Where(row => row.Source == LimitBreachSource.Measured && row.Id != cash.Id).ShouldAllBe(row => row.Assessments.Count == 0);

        var firstQuarterEnd = FundTaxRules.QuarterOf(fund.StartDate).To;
        var recorded = breaches.Where(row => row.Source != LimitBreachSource.Measured).ShouldHaveSingleItem();
        (recorded.Group, recorded.Status, recorded.FirstDay, recorded.RecordedByUserId, recorded.Title)
            .ShouldBe((FundLimitGroup.InvestmentPolicy, LimitBreachStatus.Open, firstQuarterEnd, tenantAdmin.Id, "Example: more than 10% of the fund in one issuer"));
        var material = recorded.Assessments.ShouldHaveSingleItem();
        (material.Outcome, material.AwareOn, material.ReportedOn).ShouldBe((LimitBreachOutcome.Material, firstQuarterEnd.AddDays(2), firstQuarterEnd.AddDays(7)));
        new[] { recorded.Description, notMaterial.Cause, notMaterial.Reason, material.Cause, material.Reason, material.CorrectionSteps, material.PreventionSteps, material.Timeframe }
            .ShouldAllBe(text => text!.StartsWith("Sample data: "));
    }

    // R20: two people, and nothing that the firm pays.
    internal static async Task Run_LeavesAPricingErrorOfOneDayApproved_ByASecondPerson()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var tenantAdmin = await TenantAdminAsync(db);
        var second = await db.DomainUsers.AsNoTracking().SingleAsync(person => person.Email == DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail);
        var error = (await db.PricingErrors.AsNoTracking().Include(row => row.Days).Include(row => row.Deals).Include(row => row.Lines)
            .Where(row => row.ManagedFundId == fund.Id).ToListAsync()).ShouldHaveSingleItem();

        (error.Status, error.ProposedOutcome, error.EnteredByUserId, error.ProposedByUserId, error.ApprovedByUserId)
            .ShouldBe((PricingErrorStatus.Approved, PricingErrorOutcome.Material, tenantAdmin.Id, tenantAdmin.Id, second.Id));
        (error.ReachesThreshold, error.Deals.Count, error.Lines.Count, error.FirmPaymentAmount).ShouldBe((true, 0, 0, 0m));
        (error.FoundOn, error.CorrectedOn).ShouldBe((RunDay, RunDay));
        new[] { error.Cause, error.NoticeText, error.OutcomeReason, error.PreventionSteps }.ShouldAllBe(text => text!.StartsWith("Sample data: "));

        var day = error.Days.ShouldHaveSingleItem();
        day.Date.ShouldBeLessThanOrEqualTo(fund.DealtThrough!.Value.AddDays(-7));
        day.CorrectNetAssetValue.ShouldBe(Math.Round(day.PricedNetAssetValue * 1.01m, 2, MidpointRounding.AwayFromZero));
        (await QuartersAsync(db, fund)).ShouldAllBe(row => row.AppliedDay != day.Date);
    }

    // R21: the worker makes them after the seed, and a person releases the fund update.
    internal static async Task Run_AsksForFourReportsOfTheFund_AndReleasesNoFundUpdate()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await FundAsync(db);
        var tenantAdmin = await TenantAdminAsync(db);
        var codes = new[] { DemoCatalog.FundUpdateReportCode, DemoCatalog.LimitBreachReportCode, DemoCatalog.FundTaxReturnReportCode, DemoCatalog.PricingErrorReportCode };
        var asked = (await db.ReportExecutions.AsNoTracking()
                .Join(db.Reports, row => row.ReportId, report => report.Id, (row, report) => new { report.Code, row.TriggeredByUserId, row.ParametersJson })
                .Where(row => codes.Contains(row.Code)).ToListAsync())
            .ToDictionary(row => row.Code);

        asked.Keys.ShouldBe(codes, ignoreOrder: true);
        asked.Values.ShouldAllBe(row => row.TriggeredByUserId == tenantAdmin.Id);
        string Parameter(string code, string name)
        {
            using var document = JsonDocument.Parse(asked[code].ParametersJson);
            return document.RootElement.GetProperty(name).ToString();
        }

        var quarters = await AsTenantAdminAsync(new GetFundUpdateQuartersQuery(fund.PublicId));
        var applied = (await QuartersAsync(db, fund)).Last(row => row.Status == FundTaxQuarterStatus.Applied);
        Parameter(DemoCatalog.FundUpdateReportCode, "quarterEnd").ShouldBe(quarters.Items.Where(row => row.Ready).Max(row => row.QuarterEnd).ToString("yyyy-MM-dd"));
        Parameter(DemoCatalog.LimitBreachReportCode, "quarterEnd").ShouldBe(FundTaxRules.QuarterOf(fund.StartDate).To.ToString("yyyy-MM-dd"));
        Parameter(DemoCatalog.FundTaxReturnReportCode, "taxYear").ShouldBe(applied.TaxYear.ToString());
        Parameter(DemoCatalog.PricingErrorReportCode, "pricingErrorId")
            .ShouldBe((await db.PricingErrors.Where(row => row.ManagedFundId == fund.Id).Select(row => row.PublicId).SingleAsync()).ToString());
        (await db.FundUpdateReleases.AnyAsync(row => row.ManagedFundId == fund.Id)).ShouldBeFalse();
    }

    private static Task<ManagedFund> FundAsync(ApplicationDbContext db) =>
        db.ManagedFunds.AsNoTracking().SingleAsync(row => row.Name == RichSeedManagedFund.Name);
}
