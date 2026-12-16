using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// due-diligence-decision §9.1: the records of the rich seed's Customers.
internal static class RichSeedDueDiligenceChecks
{
    internal static async Task Run_GivesEveryRichCustomerWithACustodialAccountAnApprovedRecord_ByTheirAdviserAndTheTenantAdmin()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customers = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .Where(person => person.Email.StartsWith("rich-customer-")
                && db.Accounts.Any(account => account.CustomerId == person.Id && account.CustodyMode == CustodyMode.Custodial))
            .ToListAsync();
        customers.ShouldNotBeEmpty();
        var tenantAdmin = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);

        foreach (var customer in customers)
        {
            var record = await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
                .Include(row => row.Submissions)
                .SingleOrDefaultAsync(row => row.CustomerId == customer.Id);
            record.ShouldNotBeNull(customer.Email);
            record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved, customer.Email);
            var approved = record.ApprovedSubmission!;
            approved.SubmittedByUserId.ShouldBe(customer.AdviserId, customer.Email);
            approved.DecidedByUserId.ShouldBe(tenantAdmin.Id, customer.Email);
            approved.RiskRatingReason.ShouldNotBeNullOrWhiteSpace();
        }
    }

    // due-diligence-enhanced §9.1: the Customer rated High is prepared and approved at the enhanced level, with a sale
    // agreement and a bank statement, a verification of the address and one of both sources.
    internal static async Task Run_ApprovesTheCustomerRatedHigh_AtTheEnhancedLevel()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var richCustomers = db.DomainUsers.IgnoreQueryFilters()
            .Where(person => person.Email.StartsWith("rich-customer-"))
            .Select(person => person.Id);
        var records = await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
            .Include(row => row.Parties)
            .Include(row => row.Submissions)
            .Where(row => richCustomers.Contains(row.CustomerId))
            .ToListAsync();
        var high = records.Where(row => row.Submissions.Any(submission => submission.RiskRatingBand == RiskBand.High)).ToList();
        var record = high.ShouldHaveSingleItem();
        var approved = record.ApprovedSubmission.ShouldNotBeNull();
        approved.RiskRatingBand.ShouldBe(RiskBand.High);
        records.SelectMany(row => row.Submissions)
            .Count(submission => submission.Level == DueDiligenceLevel.Enhanced && submission.CircumstanceAssessedRisk).ShouldBe(1);
        approved.Level.ShouldBe(DueDiligenceLevel.Enhanced);
        approved.Enhanced.ShouldNotBeNull().Circumstances.ShouldBe([EnhancedCircumstance.AssessedRisk]);
        approved.Enhanced!.Examines.ShouldBe([ExaminedSource.SourceOfWealth, ExaminedSource.SourceOfFunds]);
        approved.SourceOfWealth.ShouldNotBeNullOrWhiteSpace();
        approved.ShownIndicators.ShouldNotBeNull();
        var party = record.Parties.Single().Id;
        var types = await db.IdentityDocuments.AsNoTracking().IgnoreQueryFilters()
            .Where(document => document.PartyId == party)
            .Select(document => document.Type)
            .ToListAsync();
        types.ShouldContain(IdentityDocumentType.SaleAgreement);
        types.ShouldContain(IdentityDocumentType.BankDocument);
        var verifications = await db.IdentityVerifications.AsNoTracking().IgnoreQueryFilters()
            .Where(verification => verification.PartyId == party)
            .ToListAsync();
        verifications.ShouldContain(verification => verification.VerifiesAddress);
        verifications.ShouldContain(verification => verification.VerifiesSourceOfWealth && verification.VerifiesSourceOfFunds);
    }

    /// <summary>Turns the rich seed's approval at the enhanced level back into one at the standard level, with no
    /// enhanced part anywhere, as on a database the seed ran on before this slice.</summary>
    internal static async Task UndoTheEnhancedLevelOfTheRichCustomersAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE [s] SET [Level] = CASE WHEN [s].[Level] IS NULL THEN NULL ELSE 0 END, [EnhancedReason] = NULL,
                [CircumstanceHighRiskCountry] = 0, [CircumstancePoliticallyExposedPerson] = 0,
                [CircumstanceUnusualTransactions] = 0, [CircumstanceAssessedRisk] = 0,
                [ExaminesSourceOfWealth] = 0, [ExaminesSourceOfFunds] = 0, [SourceOfWealth] = NULL,
                [ShownAddressOverseas] = NULL, [ShownTaxResidencyOverseas] = NULL, [ShownHighRiskRating] = NULL
            FROM [DueDiligenceSubmissions] AS [s]
            JOIN [DueDiligenceRecords] AS [r] ON [r].[Id] = [s].[RecordId]
            JOIN [Users] AS [u] ON [u].[Id] = [r].[CustomerId]
            WHERE [u].[Email] LIKE N'rich-customer-%';
            """);
    }

    internal static async Task<int> EnhancedApprovalCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var richCustomers = db.DomainUsers.IgnoreQueryFilters()
            .Where(person => person.Email.StartsWith("rich-customer-"))
            .Select(person => person.Id);
        return await db.Set<Domain.Entities.DueDiligenceSubmission>().IgnoreQueryFilters()
            .CountAsync(submission => submission.Level == DueDiligenceLevel.Enhanced
                                      && db.DueDiligenceRecords.Any(record =>
                                          record.Id == submission.RecordId && richCustomers.Contains(record.CustomerId)));
    }

    internal static async Task Run_LeavesAChangeInPreparation_AndOneSubmitted_BesideTheirApprovals()
    {
        var settings = RichSeedWholeRunTests.Settings;
        var (inPreparation, submitted) = RichSeedDueDiligence.ChangeCustomers(settings, RichSeedPeople.Plan(settings));

        (await RecordOfAsync(inPreparation.Email)).ChangeStatus.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        var change = await RecordOfAsync(submitted.Email);
        change.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        change.ChangeStatus.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
    }

    internal static async Task Run_RestrictsOneCustomer_AndRestrictsAndLiftsAnother_AsTheSecondTenantAdmin()
    {
        var settings = RichSeedWholeRunTests.Settings;
        var (restricted, lifted) = RichSeedDueDiligence.RestrictedCustomers(settings, RichSeedPeople.Plan(settings));
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var second = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(person => person.Email == DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail);

        var inForce = await RestrictionsOfAsync(db, restricted.Email);
        inForce.ShouldHaveSingleItem().InForce.ShouldBeTrue();
        inForce[0].SetByUserId.ShouldBe(second.Id);
        var liftedOnes = await RestrictionsOfAsync(db, lifted.Email);
        liftedOnes.ShouldHaveSingleItem().InForce.ShouldBeFalse();
        liftedOnes[0].LiftedByUserId.ShouldBe(second.Id);
    }

    // due-diligence-screening §9.1: every approved rich-seed Customer has a screening that covers the approved submission.
    internal static async Task Run_GivesEveryApprovedRichCustomerAScreeningThatCoversIt()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var richCustomers = db.DomainUsers.IgnoreQueryFilters()
            .Where(person => person.Email.StartsWith("rich-customer-"))
            .Select(person => person.Id);
        var records = await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .Where(row => richCustomers.Contains(row.CustomerId) && row.Status == DueDiligenceSubmissionStatus.Approved)
            .ToListAsync();
        records.ShouldNotBeEmpty();
        foreach (var record in records)
        {
            var screenings = await db.DueDiligenceScreenings.AsNoTracking().IgnoreQueryFilters()
                .Where(screening => screening.RecordId == record.Id)
                .ToListAsync();
            screenings.ShouldContain(screening => screening.Kind == ScreeningKind.OwnSearch
                                                  && screening.Searched == RichSeedDueDiligence.OwnSearchText
                                                  && screening.Covers(record.ApprovedSubmission!.ParticularsOf(record.CustomerParty)),
                record.CustomerId.ToString());
        }
    }

    // due-diligence-screening §9.1: the restricted Customer's restriction is set by a match on a sanctions list, and the
    // Customer of a match as a politically exposed person is approved at the enhanced level with that circumstance.
    internal static async Task Run_MatchesAHitOnASanctionsList_ThatSetsTheRestriction_AndApprovesAPoliticallyExposedPersonAtTheEnhancedLevel()
    {
        var settings = RichSeedWholeRunTests.Settings;
        var plan = RichSeedPeople.Plan(settings);
        var (restricted, _) = RichSeedDueDiligence.RestrictedCustomers(settings, plan);
        var exposed = RichSeedDueDiligence.PoliticallyExposedCustomer(settings, plan);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var restriction = (await RestrictionsOfAsync(db, restricted.Email)).ShouldHaveSingleItem();
        restriction.Reason.ShouldBe("A screening hit on a sanctions list was marked as a match.");
        var sanctions = (await HitsOfAsync(db, restricted.Email)).Single(hit => hit.Kind == ScreeningHitKind.Sanctions);
        (sanctions.Status, sanctions.RestrictionId).ShouldBe((ScreeningHitStatus.Match, (int?)restriction.Id));

        var match = (await HitsOfAsync(db, exposed.Email)).Single(hit => hit.Kind == ScreeningHitKind.PoliticallyExposedPerson);
        match.Status.ShouldBe(ScreeningHitStatus.Match);
        var record = await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
            .Include(row => row.Submissions)
            .SingleAsync(row => row.Id == match.RecordId);
        var approved = record.ApprovedSubmission.ShouldNotBeNull();
        approved.Number.ShouldBe(2);
        approved.Level.ShouldBe(DueDiligenceLevel.Enhanced);
        approved.CircumstancePoliticallyExposedPerson.ShouldBeTrue();
        approved.ShownPoliticallyExposedPersonMatch.ShouldBe(true);
    }

    // due-diligence-screening §9.1: among the Customers without a Custodial account, as far as the scale has them, a hit
    // that is Open, one proposed as not a match, and one the two demo TenantAdmins made NotAMatch, approved after it.
    internal static async Task Run_LeavesHitsInEachStatus_AsFarAsTheScaleHasTheCustomers()
    {
        var settings = RichSeedWholeRunTests.Settings;
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var (customer, state) in RichSeedDueDiligence.OtherStates(settings, RichSeedPeople.Plan(settings)))
        {
            var expected = state switch
            {
                "HitOpen" => ScreeningHitStatus.Open,
                "HitProposed" => ScreeningHitStatus.NotAMatchProposed,
                "HitNotAMatch" => ScreeningHitStatus.NotAMatch,
                _ => (ScreeningHitStatus?)null
            };
            if (expected is null)
            {
                continue;
            }

            (await HitsOfAsync(db, customer.Email)).ShouldHaveSingleItem().Status.ShouldBe(expected.Value, state);
            (await RecordOfAsync(customer.Email)).Status.ShouldBe(
                state == "HitNotAMatch" ? DueDiligenceSubmissionStatus.Approved : DueDiligenceSubmissionStatus.Submitted, state);
        }
    }

    // due-diligence-review §9.1: four approved Customers due for review, as far as the scale has them, each in its state,
    // and a match on a sanctions list after the approval. No scheduled review: the seed approves on the day it runs.
    // After a top-up run (topUp), the change that waits answers nothing, and the match is gone with the screenings the
    // whole-run test removed before.
    internal static async Task Run_MakesApprovedCustomersDue_AndRaisesTheMatchOfTheRestrictedCustomer(bool topUp = false)
    {
        var settings = RichSeedWholeRunTests.Settings;
        var plan = RichSeedPeople.Plan(settings);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantAdmin = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);
        foreach (var (customer, state) in RichSeedDueDiligence.ReviewCustomers(settings, plan))
        {
            var record = await RecordOfAsync(customer.Email);
            var reasons = await ReasonsOfAsync(db, record.Id);
            var reason = reasons.ShouldHaveSingleItem(state);
            switch (state)
            {
                case "ByHand":
                    (reason.Kind, reason.Status, reason.Note).ShouldBe(
                        (ReviewReasonKind.RaisedByPerson, ReviewReasonStatus.Open, "Sample data: an invented reason."));
                    break;
                case "TaxResidency":
                    (reason.Kind, reason.Status, reason.ResidencyTo).ShouldBe(
                        (ReviewReasonKind.TaxResidencyChanged, ReviewReasonStatus.Open, (TaxResidency?)TaxResidency.Overseas));
                    break;
                case "Answered":
                    (reason.Kind, reason.Status).ShouldBe((ReviewReasonKind.RaisedByPerson, ReviewReasonStatus.Open));
                    if (!topUp)
                    {
                        record.ChangeStatus.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
                        (await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
                                .Where(row => row.Id == record.Id)
                                .SelectMany(row => row.Submissions)
                                .Where(submission => submission.Status == DueDiligenceSubmissionStatus.Submitted)
                                .SelectMany(submission => submission.Answers)
                                .Select(row => row.ReasonId)
                                .ToListAsync())
                            .ShouldBe([reason.Id]);
                    }

                    break;
                case "NoUpdate":
                    (reason.Kind, reason.Status, reason.ClosedHow, reason.ClosedByUserId).ShouldBe(
                        (ReviewReasonKind.RaisedByPerson, ReviewReasonStatus.Closed, (ReviewClosedHow?)ReviewClosedHow.NoUpdate,
                            (int?)tenantAdmin.Id));
                    break;
            }
        }

        var (restricted, _) = RichSeedDueDiligence.RestrictedCustomers(settings, plan);
        var match = await ReasonsOfAsync(db, (await RecordOfAsync(restricted.Email)).Id);
        if (topUp)
        {
            match.ShouldBeEmpty();
        }
        else
        {
            match.ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.ScreeningMatch);
        }

        (await db.DueDiligenceReviewReasons.IgnoreQueryFilters().CountAsync(reason => reason.Kind == ReviewReasonKind.ScheduledReview))
            .ShouldBe(0);
    }

    /// <summary>Removes the review reasons and no-update decisions of the rich seed's Customers, as on a database the seed
    /// ran on before the review existed.</summary>
    internal static async Task RemoveTheReviewsOfTheRichCustomersAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @records TABLE ([Id] int);
            INSERT INTO @records SELECT [r].[Id] FROM [DueDiligenceRecords] AS [r]
                JOIN [Users] AS [u] ON [u].[Id] = [r].[CustomerId] WHERE [u].[Email] LIKE N'rich-customer-%';
            DELETE FROM [DueDiligenceSubmissionReviewReasons]
                WHERE [ReasonId] IN (SELECT [Id] FROM [DueDiligenceReviewReasons] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceReviewReasons] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceNoUpdateDecisions] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceReviewChecks] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            """);
    }

    /// <summary>The review reasons of the rich seed's Customers.</summary>
    internal static async Task<int> ReviewReasonCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceReviewReasons.IgnoreQueryFilters()
            .CountAsync(reason => db.DueDiligenceRecords.Any(record => record.Id == reason.RecordId
                && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-"))));
    }

    private static Task<List<Domain.Entities.DueDiligenceReviewReason>> ReasonsOfAsync(ApplicationDbContext db, int recordId) =>
        db.DueDiligenceReviewReasons.AsNoTracking().IgnoreQueryFilters().Where(reason => reason.RecordId == recordId).ToListAsync();

    /// <summary>Removes the screenings and the hits of the rich seed's Customers, as on a database the seed ran on before
    /// screening existed.</summary>
    internal static async Task RemoveTheScreeningsOfTheRichCustomersAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @records TABLE ([Id] int);
            INSERT INTO @records SELECT [r].[Id] FROM [DueDiligenceRecords] AS [r]
                JOIN [Users] AS [u] ON [u].[Id] = [r].[CustomerId] WHERE [u].[Email] LIKE N'rich-customer-%';
            DELETE FROM [DueDiligenceSubmissionReviewReasons]
                WHERE [ReasonId] IN (SELECT [Id] FROM [DueDiligenceReviewReasons] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceReviewReasons] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceNoUpdateDecisions] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceReviewChecks] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceScreeningHitActions]
                WHERE [HitId] IN (SELECT [Id] FROM [DueDiligenceScreeningHits] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceScreeningResults]
                WHERE [HitId] IN (SELECT [Id] FROM [DueDiligenceScreeningHits] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceScreeningHits] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceScreenings] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            """);
    }

    /// <summary>The screenings of the rich seed's Customers.</summary>
    internal static async Task<int> ScreeningCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceScreenings.IgnoreQueryFilters()
            .CountAsync(screening => db.DueDiligenceRecords.Any(record => record.Id == screening.RecordId
                && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-"))));
    }

    private static Task<List<Domain.Entities.ScreeningHit>> HitsOfAsync(ApplicationDbContext db, string email) =>
        db.ScreeningHits.AsNoTracking().IgnoreQueryFilters()
            .Where(hit => db.DueDiligenceRecords.Any(record => record.Id == hit.RecordId
                && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email == email)))
            .ToListAsync();

    internal static async Task Run_GivesEachSeededDocumentOneCopy_OnAHostThatTakesThem()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var documents = await db.IdentityDocuments.AsNoTracking().IgnoreQueryFilters()
            .Include(row => row.Files)
            .Where(row => db.DueDiligenceRecords.IgnoreQueryFilters().Any(record =>
                record.Parties.Any(party => party.Id == row.PartyId)
                && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-"))))
            .ToListAsync();
        documents.ShouldNotBeEmpty();
        documents.ShouldAllBe(document => document.Files.Count == 1 && document.Files[0].ContentType == "image/png");
    }

    // due-diligence-identity-checks §9.1: among the Customers without a Custodial account, as far as the scale has them,
    // a record in preparation with an answered check whose two results match; one with a check whose date of birth did
    // not match and a second that waits; and a ready record verified electronically from a check, with a link by
    // Biometric that is complete. Every check is written as answered, with a sample reference and consent.
    internal static async Task Run_LeavesIdentityChecksInEachState_AsFarAsTheScaleHasTheCustomers()
    {
        var settings = RichSeedWholeRunTests.Settings;
        foreach (var (customer, state) in RichSeedDueDiligence.OtherStates(settings, RichSeedPeople.Plan(settings))
                     .Where(entry => entry.State.StartsWith("Check", StringComparison.Ordinal)))
        {
            var checks = await ChecksOfAsync(customer.Email);
            var verifications = await CheckedVerificationsOfAsync(customer.Email);
            checks.ShouldAllBe(check => check.ConsentHow == "Sample data: an invented consent.", state);
            checks.Where(check => check.Status == IdentityCheckStatus.Answered)
                .ShouldAllBe(check => check.Reference!.StartsWith("SAMPLE") && check.Results.All(result => result.Source.StartsWith("Sample")), state);
            switch (state)
            {
                case "CheckAnswered":
                    var answered = checks.ShouldHaveSingleItem(state);
                    answered.Status.ShouldBe(IdentityCheckStatus.Answered);
                    answered.Results.Count.ShouldBe(2);
                    answered.Results.ShouldAllBe(result => result.Name == IdentityCheckOutcome.Matched
                                                           && result.DateOfBirth == IdentityCheckOutcome.Matched);
                    verifications.ShouldBeEmpty(state);
                    (await RecordOfAsync(customer.Email)).Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation, state);
                    break;
                case "CheckNotMatched":
                    checks.Count.ShouldBe(2, state);
                    checks.Single(check => check.Status == IdentityCheckStatus.Answered).Results
                        .ShouldContain(result => result.DateOfBirth == IdentityCheckOutcome.NotMatched);
                    checks.Count(check => check.Status == IdentityCheckStatus.Pending).ShouldBe(1, state);
                    verifications.ShouldBeEmpty(state);
                    break;
                case "CheckBiometric":
                    var check = checks.ShouldHaveSingleItem(state);
                    var verification = verifications.ShouldHaveSingleItem(state);
                    (verification.Method, verification.IsInForce).ShouldBe((VerificationMethod.Electronic, true));
                    verification.IdentityChecks.Single().IdentityCheckId.ShouldBe(check.Id);
                    verification.Link!.Mechanism.ShouldBe(LinkMechanism.Biometric);
                    verification.Link.IsOpen.ShouldBeFalse();
                    (await RecordOfAsync(customer.Email)).Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation, state);
                    break;
                default:
                    throw new InvalidOperationException(state);
            }
        }
    }

    // due-diligence-identity-checks §9.1: a Customer with a Custodial account is verified by an electronic verification
    // that rests on an answered check, with a link by first payment that is open.
    internal static async Task Run_GivesACustodialCustomerAVerificationFromACheck_WithAnOpenLinkByFirstPayment()
    {
        var settings = RichSeedWholeRunTests.Settings;
        var customer = RichSeedDueDiligence.FirstPaymentCustomer(settings, RichSeedPeople.Plan(settings));

        var verification = (await CheckedVerificationsOfAsync(customer.Email)).ShouldHaveSingleItem();

        (verification.Method, verification.IsInForce, verification.Source).ShouldBe((VerificationMethod.Electronic, true, (string?)null));
        verification.Link!.Mechanism.ShouldBe(LinkMechanism.FirstPayment);
        verification.Link.IsOpen.ShouldBeTrue();
        var check = (await ChecksOfAsync(customer.Email)).ShouldHaveSingleItem();
        check.Status.ShouldBe(IdentityCheckStatus.Answered);
        verification.IdentityChecks.Single().IdentityCheckId.ShouldBe(check.Id);
    }

    /// <summary>Removes the identity checks of the rich seed's Customers and the verifications that rest on them, as on a
    /// database the seed ran on before identity checks existed.</summary>
    internal static async Task RemoveTheIdentityChecksOfTheRichCustomersAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @checks TABLE ([Id] int);
            INSERT INTO @checks SELECT [c].[Id] FROM [DueDiligenceIdentityChecks] AS [c]
                JOIN [DueDiligenceRecords] AS [r] ON [r].[Id] = [c].[RecordId]
                JOIN [Users] AS [u] ON [u].[Id] = [r].[CustomerId] WHERE [u].[Email] LIKE N'rich-customer-%';
            DECLARE @verifications TABLE ([Id] int);
            INSERT INTO @verifications SELECT DISTINCT [VerificationId] FROM [DueDiligenceVerificationIdentityChecks]
                WHERE [IdentityCheckId] IN (SELECT [Id] FROM @checks);
            DELETE FROM [DueDiligenceVerificationIdentityChecks] WHERE [IdentityCheckId] IN (SELECT [Id] FROM @checks);
            DELETE FROM [DueDiligenceSubmissionVerifications] WHERE [VerificationId] IN (SELECT [Id] FROM @verifications);
            DELETE FROM [DueDiligenceVerificationDocuments] WHERE [VerificationId] IN (SELECT [Id] FROM @verifications);
            DELETE FROM [DueDiligenceVerifications] WHERE [Id] IN (SELECT [Id] FROM @verifications);
            DELETE FROM [DueDiligenceIdentityCheckResults] WHERE [IdentityCheckId] IN (SELECT [Id] FROM @checks);
            DELETE FROM [DueDiligenceIdentityChecks] WHERE [Id] IN (SELECT [Id] FROM @checks);
            """);
    }

    /// <summary>The identity checks of the rich seed's Customers.</summary>
    internal static async Task<int> IdentityCheckCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceIdentityChecks.IgnoreQueryFilters()
            .CountAsync(check => db.DueDiligenceRecords.Any(record => record.Id == check.RecordId
                && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-customer-"))));
    }

    private static async Task<List<Domain.Entities.DueDiligenceIdentityCheck>> ChecksOfAsync(string email)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceIdentityChecks.AsNoTracking().IgnoreQueryFilters()
            .Include(check => check.Results)
            .Where(check => db.DueDiligenceRecords.Any(record => record.Id == check.RecordId
                && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email == email)))
            .ToListAsync();
    }

    /// <summary>The verifications of the Customer party of <paramref name="email"/> that rest on an identity check.</summary>
    private static async Task<List<Domain.Entities.IdentityVerification>> CheckedVerificationsOfAsync(string email)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.IdentityVerifications.AsNoTracking().IgnoreQueryFilters()
            .Include(verification => verification.IdentityChecks)
            .Where(verification => verification.IdentityChecks.Any()
                && db.DueDiligenceRecords.Any(record => record.Parties.Any(party => party.Id == verification.PartyId)
                    && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email == email)))
            .ToListAsync();
    }

    private static async Task<Domain.Entities.DueDiligenceRecord> RecordOfAsync(string email)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(record => db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email == email));
    }

    private static Task<List<Domain.Entities.CustomerRestriction>> RestrictionsOfAsync(ApplicationDbContext db, string email) =>
        db.CustomerRestrictions.AsNoTracking().IgnoreQueryFilters()
            .Where(row => db.DomainUsers.Any(person => person.Id == row.CustomerId && person.Email == email))
            .ToListAsync();

    /// <summary>Removes the due diligence records of the rich seed's Customers and their evidence, as on a database the
    /// seed ran on before records existed.</summary>
    internal static Task RemoveTheRecordsOfTheRichCustomersAsync() => RemoveTheRecordsAsync("rich-customer-");

    /// <summary>Due-diligence-entities §9.1: removes the records of the company and the trusts, as on a database the seed
    /// ran on before them; their Customers and the trust's Custodial account stay.</summary>
    internal static Task RemoveTheEntityRecordsAsync() => RemoveTheRecordsAsync("rich-entity-");

    private static async Task RemoveTheRecordsAsync(string emailPrefix)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @records TABLE ([Id] int);
            INSERT INTO @records SELECT [r].[Id] FROM [DueDiligenceRecords] AS [r]
                JOIN [Users] AS [u] ON [u].[Id] = [r].[CustomerId] WHERE [u].[Email] LIKE {0} + N'%';
            DECLARE @parties TABLE ([Id] int);
            INSERT INTO @parties SELECT [Id] FROM [DueDiligenceParties] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceSubmissionReviewReasons]
                WHERE [ReasonId] IN (SELECT [Id] FROM [DueDiligenceReviewReasons] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceReviewReasons] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceNoUpdateDecisions] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceReviewChecks] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceScreeningHitActions]
                WHERE [HitId] IN (SELECT [Id] FROM [DueDiligenceScreeningHits] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceScreeningResults]
                WHERE [HitId] IN (SELECT [Id] FROM [DueDiligenceScreeningHits] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceScreeningHits] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceScreenings] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceSubmissionVerifications]
                WHERE [SubmissionId] IN (SELECT [Id] FROM [DueDiligenceSubmissions] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceVerificationIdentityChecks]
                WHERE [VerificationId] IN (SELECT [Id] FROM [DueDiligenceVerifications] WHERE [PartyId] IN (SELECT [Id] FROM @parties));
            DELETE FROM [DueDiligenceIdentityCheckResults]
                WHERE [IdentityCheckId] IN (SELECT [Id] FROM [DueDiligenceIdentityChecks] WHERE [RecordId] IN (SELECT [Id] FROM @records));
            DELETE FROM [DueDiligenceIdentityChecks] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceVerificationDocuments]
                WHERE [VerificationId] IN (SELECT [Id] FROM [DueDiligenceVerifications] WHERE [PartyId] IN (SELECT [Id] FROM @parties));
            DELETE FROM [DueDiligenceVerifications] WHERE [PartyId] IN (SELECT [Id] FROM @parties);
            DELETE FROM [DueDiligenceDocumentReads]
                WHERE [DocumentId] IN (SELECT [Id] FROM [DueDiligenceDocuments] WHERE [PartyId] IN (SELECT [Id] FROM @parties));
            DELETE FROM [DueDiligenceDocumentFiles]
                WHERE [DocumentId] IN (SELECT [Id] FROM [DueDiligenceDocuments] WHERE [PartyId] IN (SELECT [Id] FROM @parties));
            DELETE FROM [DueDiligenceDocuments] WHERE [PartyId] IN (SELECT [Id] FROM @parties);
            DELETE FROM [DueDiligencePersonParticulars] WHERE [PartyId] IN (SELECT [Id] FROM @parties);
            DELETE FROM [DueDiligenceEntityParticulars] WHERE [PartyId] IN (SELECT [Id] FROM @parties);
            DELETE FROM [DueDiligenceSubmissionParties] WHERE [PartyId] IN (SELECT [Id] FROM @parties);
            DELETE FROM [DueDiligenceSubmissions] WHERE [RecordId] IN (SELECT [Id] FROM @records);
            DELETE FROM [DueDiligenceParties] WHERE [Id] IN (SELECT [Id] FROM @parties);
            DELETE FROM [DueDiligenceRecords] WHERE [Id] IN (SELECT [Id] FROM @records);
            """, emailPrefix);
    }

    // due-diligence-entities §9.1: an approved family trust at the enhanced level with the statement of R27 and a
    // Custodial account, an approved company at the standard level with no RWT rate chosen, and a trust in preparation.
    internal static async Task Run_AddsAnApprovedTrust_AnApprovedCompany_AndATrustInPreparation()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var adviser = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(person => person.Email == DevelopmentIdentitySeeder.AdviserEmail);
        var records = new List<Domain.Entities.DueDiligenceRecord>();
        foreach (var planned in RichSeedDueDiligence.EntityCustomers)
        {
            var customer = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
                .SingleAsync(person => person.Email == planned.Email);
            customer.Role.ShouldBe(UserRole.Customer);
            customer.Name.ShouldContain("Example");
            customer.AdviserId.ShouldBe(adviser.Id);
            records.Add(await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
                .Include(row => row.Parties)
                .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
                .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
                .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
                .SingleAsync(row => row.CustomerId == customer.Id));
        }

        var (trust, company, preparing) = (records[0], records[1], records[2]);
        trust.HolderKind.ShouldBe(HolderKind.Trust);
        trust.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        var approvedTrust = trust.ApprovedSubmission!;
        approvedTrust.Level.ShouldBe(DueDiligenceLevel.Enhanced);
        approvedTrust.Enhanced!.Circumstances.ShouldBe([EnhancedCircumstance.PersonalAssetVehicle]);
        approvedTrust.RiskMitigated.ShouldNotBeNullOrWhiteSpace();
        var trustParties = trust.PartiesIn(approvedTrust);
        trustParties.Count.ShouldBe(4);
        trustParties.Count(party => approvedTrust.StandingOf(party)?.BeneficialOwner is not null).ShouldBe(2);
        trustParties.Count(party => party.Role == PartyRole.Related && party.Kind == PartyKind.Entity).ShouldBe(1);
        approvedTrust.EntityOf(trust.CustomerParty)!.BeneficiaryClasses.ShouldNotBeNullOrWhiteSpace();
        approvedTrust.EntityOf(trust.CustomerParty)!.LegalName!.ShouldContain("Example");
        (await db.Accounts.IgnoreQueryFilters().CountAsync(account =>
            account.CustomerId == trust.CustomerId && account.CustodyMode == CustodyMode.Custodial)).ShouldBe(1);

        company.HolderKind.ShouldBe(HolderKind.Company);
        company.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        company.ApprovedSubmission!.Level.ShouldBe(DueDiligenceLevel.Standard);
        var director = company.PartiesIn(company.ApprovedSubmission).Single(party => party.Role == PartyRole.Related);
        var standing = company.ApprovedSubmission.StandingOf(director)!;
        standing.Positions.ShouldContain(PartyPosition.Director);
        standing.ActsOnBehalf.ShouldBeTrue();
        standing.HoldsLogin.ShouldBeTrue();
        var profile = await db.CustomerTaxProfiles.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(row => row.UserId == company.CustomerId);
        profile.IrdNumberHeld.ShouldBeTrue();
        profile.RwtRatePercent.ShouldBeNull();

        preparing.HolderKind.ShouldBe(HolderKind.Trust);
        preparing.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        preparing.Missing().ShouldContain(DueDiligenceItem.LoginHolder);
        preparing.Missing().ShouldContain(DueDiligenceItem.RelatedParty);
        preparing.PartiesIn(preparing.CurrentSubmission)
            .Where(party => party.Role == PartyRole.Related)
            .ShouldContain(party => preparing.MissingOf(party).Contains(DueDiligenceItem.DateOfBirth));
    }

    internal static async Task<int> EntityRecordCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceRecords.IgnoreQueryFilters()
            .CountAsync(record => db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-entity-")));
    }

    internal static async Task<int> RecordCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DueDiligenceRecords.IgnoreQueryFilters().CountAsync();
    }

    /// <summary>Account-monitoring §9.1: the alerts by hand in their states, the closings by the demo TenantAdmin, the
    /// reason of the alert that was not explained, the alert of the rule NewPayee, the suspicion record, and
    /// checkedThrough at the end of the seed.</summary>
    internal static async Task Run_RaisesAlertsInTheirStates_ASuspicionRecord_AndChecksTheDemoTenantThroughTheEndOfTheSeed(
        DateTimeOffset seedStarted)
    {
        var settings = RichSeedWholeRunTests.Settings;
        var plan = RichSeedPeople.Plan(settings);
        var states = RichSeedDueDiligence.MonitoringCustomers(settings, plan);
        states.Select(state => state.State).ShouldBe(RichSeedDueDiligence.MonitoringStateOrder);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantAdmin = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);
        var demo = await db.Tenants.AsNoTracking().IgnoreQueryFilters().SingleAsync(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode);
        foreach (var (customer, state) in states)
        {
            var person = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
                .SingleAsync(row => row.Email == customer.Email && row.TenantId == demo.Id);
            var adviser = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
                .SingleAsync(row => row.Email == customer.AdviserEmail && row.TenantId == demo.Id);
            var alert = (await db.MonitoringAlerts.AsNoTracking().IgnoreQueryFilters()
                    .Where(row => row.CustomerId == person.Id && row.Rule == MonitoringRule.RaisedByPerson).ToListAsync())
                .ShouldHaveSingleItem(state);
            (alert.RaisedByUserId, alert.Note).ShouldBe(((int?)adviser.Id, (string?)RichSeedDueDiligence.MonitoringAlertNote));
            var reasons = await db.DueDiligenceReviewReasons.AsNoTracking().IgnoreQueryFilters()
                .Where(reason => reason.AlertId == alert.Id).ToListAsync();
            switch (state)
            {
                case "Open":
                    alert.Status.ShouldBe(MonitoringAlertStatus.Open);
                    reasons.ShouldBeEmpty();
                    break;
                case "Explained":
                    (alert.Status, alert.Outcome, alert.ClosedByUserId).ShouldBe(
                        (MonitoringAlertStatus.Closed, (AlertOutcome?)AlertOutcome.Explained, (int?)tenantAdmin.Id));
                    reasons.ShouldBeEmpty();
                    break;
                case "Unexplained":
                    (alert.Status, alert.Outcome, alert.ClosedByUserId).ShouldBe(
                        (MonitoringAlertStatus.Closed, (AlertOutcome?)AlertOutcome.Unexplained, (int?)tenantAdmin.Id));
                    reasons.ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.MonitoringAlert);
                    var record = await db.SuspicionRecords.AsNoTracking().IgnoreQueryFilters().Include(row => row.Alerts)
                        .Where(row => row.CustomerId == person.Id).ToListAsync();
                    var suspicion = record.ShouldHaveSingleItem();
                    (suspicion.Status, suspicion.Reference, suspicion.Grounds, suspicion.OpenedByUserId).ShouldBe(
                        (SuspicionStatus.Reported, (string?)RichSeedDueDiligence.SuspicionReference, RichSeedDueDiligence.SuspicionGrounds,
                            tenantAdmin.Id));
                    suspicion.Alerts.Select(row => row.AlertId).ShouldBe([alert.Id]);
                    break;
            }
        }

        var newPayee = await db.MonitoringAlerts.AsNoTracking().IgnoreQueryFilters()
            .Where(row => row.Rule == MonitoringRule.NewPayee).ToListAsync();
        newPayee.ShouldHaveSingleItem().Status.ShouldBe(MonitoringAlertStatus.Open);
        newPayee[0].SubjectWithdrawalId.ShouldNotBeNull();
        (await db.SuspicionRecords.IgnoreQueryFilters().CountAsync()).ShouldBe(1);

        var checkedThrough = await db.MonitoringCheckStates.AsNoTracking().IgnoreQueryFilters()
            .Where(state => state.TenantId == demo.Id).Select(state => state.CheckedThrough).SingleAsync();
        checkedThrough.ShouldBeGreaterThan(seedStarted);
        var latestAlert = await db.MonitoringAlerts.AsNoTracking().IgnoreQueryFilters().MaxAsync(row => row.RaisedAt);
        checkedThrough.ShouldBeGreaterThanOrEqualTo(latestAlert);
    }

    /// <summary>Removes the alerts, the suspicion records and the reasons of alerts of the rich seed's Customers, as on a
    /// database the seed ran on before account monitoring existed.</summary>
    internal static async Task RemoveTheMonitoringOfTheRichCustomersAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @alerts TABLE ([Id] int);
            INSERT INTO @alerts SELECT [a].[Id] FROM [MonitoringAlerts] AS [a]
                JOIN [Users] AS [u] ON [u].[Id] = [a].[CustomerId] WHERE [u].[Email] LIKE N'rich-customer-%';
            DELETE FROM [SuspicionRecordAlerts] WHERE [AlertId] IN (SELECT [Id] FROM @alerts);
            DELETE FROM [SuspicionRecords] WHERE [CustomerId] IN (SELECT [Id] FROM [Users] WHERE [Email] LIKE N'rich-customer-%');
            DELETE FROM [DueDiligenceSubmissionReviewReasons]
                WHERE [ReasonId] IN (SELECT [Id] FROM [DueDiligenceReviewReasons] WHERE [AlertId] IN (SELECT [Id] FROM @alerts));
            DELETE FROM [DueDiligenceReviewReasons] WHERE [AlertId] IN (SELECT [Id] FROM @alerts);
            DELETE FROM [MonitoringAlerts] WHERE [Id] IN (SELECT [Id] FROM @alerts);
            """);
    }

    /// <summary>The alerts of the rich seed's Customers.</summary>
    internal static async Task<int> MonitoringAlertCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.MonitoringAlerts.IgnoreQueryFilters()
            .CountAsync(alert => db.DomainUsers.Any(person => person.Id == alert.CustomerId && person.Email.StartsWith("rich-customer-")));
    }

    // Due-diligence-file-and-register §9.1: the end in force of the first rich-seed Customer with no open account, on the
    // day of the seed, and the withdrawn end of the second, both stated and withdrawn by the demo TenantAdmin.
    internal static async Task Run_EndsTheRelationshipOfACustomerWithNoOpenAccount_AndWithdrawsTheEndOfASecond()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantAdmin = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);
        var ends = await db.BusinessRelationshipEnds.AsNoTracking().IgnoreQueryFilters()
            .Where(end => db.DomainUsers.Any(person => person.Id == end.CustomerId && person.Email.StartsWith("rich-")))
            .ToListAsync();
        ends.Count.ShouldBe(2);
        var inForce = ends.Where(end => end.WithdrawnAt == null).ShouldHaveSingleItem();
        var withdrawn = ends.Where(end => end.WithdrawnAt != null).ShouldHaveSingleItem();
        inForce.CustomerId.ShouldNotBe(withdrawn.CustomerId);
        (inForce.Note, inForce.RecordedByUserId).ShouldBe((RichSeedDueDiligence.RelationshipEndNote, tenantAdmin.Id));
        (withdrawn.WithdrawalNote, withdrawn.WithdrawnByUserId).ShouldBe((RichSeedDueDiligence.RelationshipWithdrawalNote, tenantAdmin.Id));
        inForce.EndedOn.ShouldBe(DateOnly.FromDateTime(inForce.RecordedAt.UtcDateTime));
        foreach (var end in ends)
        {
            (await db.Accounts.IgnoreQueryFilters().AnyAsync(account => account.CustomerId == end.CustomerId && account.Status == AccountStatus.Open))
                .ShouldBeFalse();
        }
    }

    /// <summary>Removes the ends of the rich-seed Customers, as a database the seed ran on before this slice has none.</summary>
    internal static async Task RemoveTheRelationshipEndsOfTheRichCustomersAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            DELETE FROM [BusinessRelationshipEnds]
            WHERE [CustomerId] IN (SELECT [Id] FROM [Users] WHERE [Email] LIKE N'rich-%');
            """);
    }

    internal static async Task<int> RelationshipEndCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.BusinessRelationshipEnds.IgnoreQueryFilters()
            .CountAsync(end => db.DomainUsers.Any(person => person.Id == end.CustomerId && person.Email.StartsWith("rich-")));
    }
}
