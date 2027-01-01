using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static TestApp;

/// <summary>
/// Rich-demo-seed R4–R43 on one run: a whole seed takes minutes, so the checks of each part run against the same run
/// rather than each test seeding again. The checks live in the <c>*Checks</c> classes of this folder.
/// </summary>
[Parallelizable]
public class RichSeedWholeRunTests : TestBase
{
    internal static readonly RichSeedSettings Settings = new(RichSeedSettings.DefaultSeed, 0.125m);

    // The rich seed runs on top of the Development seed, as webapi in Development has written it.
    [SetUp]
    public async Task SeedTheDemoFirm()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await DevelopmentIdentitySeeder.SeedFirmsAsync(scope.ServiceProvider, CancellationToken.None);
        await TestSeed.SeedAsync(scope.ServiceProvider, CancellationToken.None);
    }

    [Test]
    public async Task Run_WritesEveryPart_AndASecondRunWritesNothing()
    {
        // R4: a marker in another tenant does not count.
        var other = await CreateTenantAsync("Other Firm", "other");
        await CreatePersonAsync(
            UserRole.Adviser, "Rich Adviser 1", RichSeedRunner.MarkerEmail, DevelopmentIdentitySeeder.AdviserPassword, other.Id);
        // R22: a price already stored is kept.
        var stored = await RichSeedMarketDataChecks.StoreAPriceAsync();
        var demo2 = await RichSeedPeopleChecks.EmailsOfAsync(DevelopmentIdentitySeeder.SecondTenantCode);

        var seedStarted = DateTimeOffset.UtcNow;
        (await RunAsync()).ShouldBe(RichSeedResult.Seeded);

        await RichSeedManagedFundChecks.Run_WritesAManagedFund_WithItsAccountsAtTheBankAndTheCustodian_AndAFirmBankAccount();
        await RichSeedManagedFundChecks.Run_GivesTwentyFiveAccountsUnitsByADealtApplication_AndOneMoneyAndNoUnit();
        await RichSeedManagedFundChecks.Run_SettlesTheApplications_AndGivesTheFundAHistoryOfItsOwn();
        await RichSeedManagedFundChecks.Run_ValuesAndPricesTheFundThroughTheLastFinalDay_AndLeavesNoPriceHeld();
        await RichSeedManagedFundChecks.Run_LeavesWorkInProgressOnTheFund_ByThePeopleTheFlowsName();

        await RichSeedFundTaxChecks.Run_AddsTwentyCustomers_EachWithAnApprovedRecord_AndOneAccountOfTheFund();
        await RichSeedFundTaxChecks.Run_GivesTheFundTwentyInvestorsOrMore_AndNoneAboveTwentyPercent();
        await RichSeedFundTaxChecks.Run_StatesTheTaxSettingsOnTheSetUpDay_FromTheStartDay();
        await RichSeedFundTaxChecks.Run_StoresTheTaxDetailsOfTheUnitHolders_ByTheirAdviser();
        await RichSeedFundTaxChecks.Run_StatesATargetMixWithThreeRanges_ThatHoldsFromTheFirstDay();
        await RichSeedFundTaxChecks.Run_StoresAnIncomeAnAttributionAndACheckOfTheLimits_ForEveryDayOfTheFund();
        await RichSeedFundTaxChecks.Run_AppliesTheFirstQuarter_WithALineOfEachUnitHolder_AndLeavesItsPaymentDue();
        await RichSeedFundTaxChecks.Run_OpensThreeBreachesInTheFirstDays_AndEndsEachWhenItIsBackInside();
        await RichSeedFundTaxChecks.Run_CarriesTheTotalsOfAnAppliedQuarter_InItsLinesTheRegisterTheLedgerAndTheFundValuation();
        await RichSeedFundTaxChecks.Run_WritesTheFundUpdateSettings_AndMakesTheReturnOfTheLatestAppliedQuarter();
        await RichSeedFundTaxChecks.Run_AssessesTheCashBreachAsNotMaterial_AndLeavesARecordedMaterialBreachOpen();
        await RichSeedFundTaxChecks.Run_LeavesAPricingErrorOfOneDayApproved_ByASecondPerson();
        await RichSeedFundTaxChecks.Run_AsksForFourReportsOfTheFund_AndReleasesNoFundUpdate();

        await RichSeedPeopleChecks.Run_CreatesThePlannedAdvisersAndCustomersInTenantDemo();
        await RichSeedPeopleChecks.Run_CustomersCanSignInWithTheDevelopmentPassword();
        await RichSeedPeopleChecks.Run_SavesThePlannedTaxProfiles();
        await RichSeedPeopleChecks.Run_IsWrittenByTheDemoTenantAdmin();

        await RichSeedMarketDataChecks.Run_WritesAPriceForEveryWeekdayOfTheWindow_ForEachPricedDemoInstrument();
        await RichSeedMarketDataChecks.Run_KeepsEveryPriceWithinFortyPercentOfItsOpening();
        await RichSeedMarketDataChecks.Run_WritesARateForEveryDayOfTheWindow_ForEachSeededPair();
        await RichSeedMarketDataChecks.Run_KeepsAPriceAlreadyStored(stored);
        await RichSeedMarketDataChecks.Run_MarksEveryPriceAndRateItWrote_WithTheSourceSeed(stored);
        await RichSeedMarketDataChecks.Run_EndsEverySeriesWrittenInFull_OnTheRunDay();

        await RichSeedExternalChecks.Run_OpensThePlannedAccounts_AsTheirAdvisers();
        await RichSeedExternalChecks.Run_CreatesOneTransactionPerPlannedEntry_AndTheReversals();
        await RichSeedExternalChecks.Run_EachLateStockIn_CausesALedgerReplayOfItsHolding();
        await RichSeedExternalChecks.Run_TransactionsAreEnteredByTheAccountsAdviser();

        await RichSeedDueDiligenceChecks.Run_GivesEveryRichCustomerWithACustodialAccountAnApprovedRecord_ByTheirAdviserAndTheTenantAdmin();
        await RichSeedDueDiligenceChecks.Run_ApprovesTheCustomerRatedHigh_AtTheEnhancedLevel();
        await RichSeedDueDiligenceChecks.Run_LeavesAChangeInPreparation_AndOneSubmitted_BesideTheirApprovals();
        await RichSeedDueDiligenceChecks.Run_RestrictsOneCustomer_AndRestrictsAndLiftsAnother_AsTheSecondTenantAdmin();
        await RichSeedDueDiligenceChecks.Run_GivesEachSeededDocumentOneCopy_OnAHostThatTakesThem();
        await RichSeedDueDiligenceChecks.Run_GivesEveryApprovedRichCustomerAScreeningThatCoversIt();
        await RichSeedDueDiligenceChecks.Run_MatchesAHitOnASanctionsList_ThatSetsTheRestriction_AndApprovesAPoliticallyExposedPersonAtTheEnhancedLevel();
        await RichSeedDueDiligenceChecks.Run_LeavesHitsInEachStatus_AsFarAsTheScaleHasTheCustomers();
        await RichSeedDueDiligenceChecks.Run_LeavesIdentityChecksInEachState_AsFarAsTheScaleHasTheCustomers();
        await RichSeedDueDiligenceChecks.Run_GivesACustodialCustomerAVerificationFromACheck_WithAnOpenLinkByFirstPayment();
        await RichSeedDueDiligenceChecks.Run_MakesApprovedCustomersDue_AndRaisesTheMatchOfTheRestrictedCustomer();
        await RichSeedDueDiligenceChecks.Run_AddsAnApprovedTrust_AnApprovedCompany_AndATrustInPreparation();
        await RichSeedDueDiligenceChecks.Run_RaisesAlertsInTheirStates_ASuspicionRecord_AndChecksTheDemoTenantThroughTheEndOfTheSeed(seedStarted);
        await RichSeedDueDiligenceChecks.Run_EndsTheRelationshipOfACustomerWithNoOpenAccount_AndWithdrawsTheEndOfASecond();

        await RichSeedCustodialChecks.Run_OpensCustodialAccounts_InTheFirstHalfOfTheWindow();
        await RichSeedCustodialChecks.Run_GivesEachCustodialAccountAFundedHistoryInTheWindow();
        await RichSeedCustodialChecks.Run_KeepsEachHoldingRowEqualToItsLegs();
        await RichSeedCustodialChecks.Run_LeavesALedgerThatAgrees();
        await RichSeedCustodialChecks.Run_StartsAnInterestScheduleOnTheFirstDayOfTheWindow_ForEachClientMoneyCurrency();

        await RichSeedAdviceChecks.Run_GivesTheCustomersOfTheCustodialAccountsAFactFind_WrittenByTheirAdviser();
        await RichSeedAdviceChecks.Run_GivesThemAssessments_OneSetLower_OneAboveItsCeiling_AndOneWithdrawn();

        await RichSeedRunsChecks.Run_ClosesThePeriod_WithTheNoteRichSeed_AsTheDemoTenantAdmin();
        await RichSeedRunsChecks.Run_StoresEveryPastDayOfEachRichCustodialAccount();
        await RichSeedRunsChecks.Run_StoresTheClosedDaysOfTheRichExternalAccounts();
        await RichSeedRunsChecks.Run_StartsAValuationRunForEachQuarterEndAndTwoThroughTheLastFinalDay_AndTheOtherRunsOnce_AsTheSystemAdmin(DevelopmentIdentitySeeder.SystemAdminEmail);

        await RichSeedRequestsChecks.Run_LeavesBankAccountChecksInEachStatus();
        await RichSeedRequestsChecks.Run_LeavesWithdrawalsInEachStatus_RequestedByAnAdviser_DecidedByTheTenantAdmin();
        await RichSeedRequestsChecks.Run_LeavesAdjustmentsInEachStatus_ApprovedByTheSecondTenantAdmin();
        await RichSeedRequestsChecks.Run_LeavesInKindTransfersInEachStatus();

        await RichSeedTradingChecks.Run_AssignsTheCustodialAccountsToTwoPortfolios();
        await RichSeedTradingChecks.Run_StatesThePurposeOfTheTwoPortfolios();
        await RichSeedTradingChecks.Run_LeavesARebalanceProposed_OneCancelled_AndOneConfirmed();
        await RichSeedTradingChecks.Run_PlacesAnOrderByHand_AndCancelsAnother();

        await RichSeedAdviceRecordChecks.Run_LeavesAnAdviceRecordInEachState_GivenByTheAdviserOfItsCustomer();
        await RichSeedAdviceRecordChecks.Run_KeepsAProjectionOnTheGivenDeparture_AndWorksOneOutOnTheRecordInPreparation();
        await RichSeedAdviceRecordChecks.Run_LinksOneAssignmentToItsAdvice_AndLeavesOneWithANote_AndTheOthersWithNone();
        await RichSeedAdviceRecordChecks.Run_LeavesOneReviewReasonOpenAfterAChangedFactFind_AndOneClosedWithNoNewAdvice();

        await RichSeedDisclosureChecks.Run_WritesTwoVersionsOfTheStatement_AndOneOfTheStatementOfEachAdviser();
        await RichSeedDisclosureChecks.Run_LeavesACustomerWithAWithdrawnLine_OneWhoseFeesChanged_AndOneWhoWasGivenEverything();

        await RichSeedFirmWorkChecks.Run_LeavesMigrationBatchesDraftSubmittedAndCancelled();
        await RichSeedFirmWorkChecks.Run_LeavesACorporateActionAnnouncedByHand_AndOneCancelled();
        await RichSeedFirmWorkChecks.Run_RequestsThreeReports_AndSchedulesOne();
        await RichSeedFirmWorkChecks.Run_TurnsTheStatementOnForOneCustomer_AndSchedulesItForEveryCustomer();
        await RichSeedFirmWorkChecks.Run_ClosesACustodialAccountWithAnAccountClosure();
        await RichSeedFirmWorkChecks.Run_ReconcilesEachClientMoneyAndSafekeepingAccount();

        // Rich-seed-fund-tax R22: after the counts of the runs, because this is one run more.
        await RichSeedFundTaxChecks.AFurtherRunThroughTheSameDay_StoresNothingOfTheFund(DevelopmentIdentitySeeder.SystemAdminEmail);

        // R5 (tenants R17): demo2 is untouched.
        (await RichSeedPeopleChecks.EmailsOfAsync(DevelopmentIdentitySeeder.SecondTenantCode)).ShouldBe(demo2);

        // R4, market-data-on-demand R1, R8: a second run on the same day finds the marker and tops up, and every series
        // the full run wrote already ends on the run day, so it writes nothing.
        var before = await CountsAsync();
        var advice = await RichSeedAdviceChecks.CountsAsync();
        var adviceRecords = await RichSeedAdviceRecordChecks.CountsAsync();
        var disclosure = await RichSeedDisclosureChecks.CountsAsync();
        var managedFund = await RichSeedManagedFundChecks.CountsAsync();
        var fundTax = await RichSeedFundTaxChecks.CountsAsync();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await CountsAsync()).ShouldBe(before);
        (await RichSeedAdviceChecks.CountsAsync()).ShouldBe(advice);
        (await RichSeedAdviceRecordChecks.CountsAsync()).ShouldBe(adviceRecords);
        (await RichSeedDisclosureChecks.CountsAsync()).ShouldBe(disclosure);
        (await RichSeedManagedFundChecks.CountsAsync()).ShouldBe(managedFund);
        (await RichSeedFundTaxChecks.CountsAsync()).ShouldBe(fundTax);
        await RichSeedFirmWorkChecks.Run_TurnsTheStatementOnForOneCustomer_AndSchedulesItForEveryCustomer();

        // Due-diligence-screening §9.1: on a database the seed ran on before screening existed, the top-up run gives each
        // rich-seed Customer with an approved record an own search with no hit, once.
        await RichSeedDueDiligenceChecks.RemoveTheScreeningsOfTheRichCustomersAsync();
        (await RichSeedDueDiligenceChecks.ScreeningCountAsync()).ShouldBe(0);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_GivesEveryApprovedRichCustomerAScreeningThatCoversIt();
        var screenings = await RichSeedDueDiligenceChecks.ScreeningCountAsync();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.ScreeningCountAsync()).ShouldBe(screenings);

        // Due-diligence-identity-checks §9.1: on a database the seed ran on before identity checks existed, the top-up run
        // writes the checks and the verifications that rest on them, once.
        await RichSeedDueDiligenceChecks.RemoveTheIdentityChecksOfTheRichCustomersAsync();
        (await RichSeedDueDiligenceChecks.IdentityCheckCountAsync()).ShouldBe(0);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_GivesACustodialCustomerAVerificationFromACheck_WithAnOpenLinkByFirstPayment();
        await RichSeedDueDiligenceChecks.Run_LeavesIdentityChecksInEachState_AsFarAsTheScaleHasTheCustomers();
        var identityChecks = await RichSeedDueDiligenceChecks.IdentityCheckCountAsync();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.IdentityCheckCountAsync()).ShouldBe(identityChecks);

        // Due-diligence-file-and-register §9.1: on a database the seed ran on before this slice, the top-up run states the
        // end and the withdrawn end, once.
        await RichSeedDueDiligenceChecks.RemoveTheRelationshipEndsOfTheRichCustomersAsync();
        (await RichSeedDueDiligenceChecks.RelationshipEndCountAsync()).ShouldBe(0);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_EndsTheRelationshipOfACustomerWithNoOpenAccount_AndWithdrawsTheEndOfASecond();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.RelationshipEndCountAsync()).ShouldBe(2);

        // Account-monitoring §9.1: on a database the seed ran on before account monitoring existed, the top-up run writes
        // the alerts, the closings and the suspicion record, once.
        await RichSeedDueDiligenceChecks.RemoveTheMonitoringOfTheRichCustomersAsync();
        (await RichSeedDueDiligenceChecks.MonitoringAlertCountAsync()).ShouldBe(0);
        var toppedUp = DateTimeOffset.UtcNow;
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_RaisesAlertsInTheirStates_ASuspicionRecord_AndChecksTheDemoTenantThroughTheEndOfTheSeed(toppedUp);
        var monitoringAlerts = await RichSeedDueDiligenceChecks.MonitoringAlertCountAsync();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.MonitoringAlertCountAsync()).ShouldBe(monitoringAlerts);

        // Due-diligence-review §9.1: on a database the seed ran on before the review existed, the top-up run makes the same
        // Customers due, once. The Customer whose change waits answers nothing of it: that change was submitted before; and
        // the match on a sanctions list went with the screenings removed above.
        await RichSeedDueDiligenceChecks.RemoveTheReviewsOfTheRichCustomersAsync();
        (await RichSeedDueDiligenceChecks.ReviewReasonCountAsync()).ShouldBe(0);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_MakesApprovedCustomersDue_AndRaisesTheMatchOfTheRestrictedCustomer(topUp: true);
        var reviewReasons = await RichSeedDueDiligenceChecks.ReviewReasonCountAsync();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.ReviewReasonCountAsync()).ShouldBe(reviewReasons);

        // Due-diligence-enhanced §9.1: on a database the seed ran on before the enhanced level existed, the top-up run
        // gives the Customer rated High an approval at that level, once.
        await RichSeedDueDiligenceChecks.UndoTheEnhancedLevelOfTheRichCustomersAsync();
        (await RichSeedDueDiligenceChecks.EnhancedApprovalCountAsync()).ShouldBe(0);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_ApprovesTheCustomerRatedHigh_AtTheEnhancedLevel();
        (await RichSeedDueDiligenceChecks.EnhancedApprovalCountAsync()).ShouldBe(1);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.EnhancedApprovalCountAsync()).ShouldBe(1);

        // Due-diligence-entities §9.1: on a database the seed ran on before companies and trusts existed, the top-up run adds
        // the same three records, once.
        await RichSeedDueDiligenceChecks.RemoveTheEntityRecordsAsync();
        (await RichSeedDueDiligenceChecks.EntityRecordCountAsync()).ShouldBe(0);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_AddsAnApprovedTrust_AnApprovedCompany_AndATrustInPreparation();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.EntityRecordCountAsync()).ShouldBe(3);

        // Due-diligence-decision §9.1: on a database the seed ran on before records existed, the top-up run gives the
        // rich seed's Customers their records once.
        var records = await RichSeedDueDiligenceChecks.RecordCountAsync();
        await RichSeedDueDiligenceChecks.RemoveTheRecordsOfTheRichCustomersAsync();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        await RichSeedDueDiligenceChecks.Run_GivesEveryRichCustomerWithACustodialAccountAnApprovedRecord_ByTheirAdviserAndTheTenantAdmin();
        await RichSeedDueDiligenceChecks.Run_ApprovesTheCustomerRatedHigh_AtTheEnhancedLevel();
        await RichSeedDueDiligenceChecks.Run_LeavesAChangeInPreparation_AndOneSubmitted_BesideTheirApprovals();
        (await RichSeedDueDiligenceChecks.RecordCountAsync()).ShouldBe(records);
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await RichSeedDueDiligenceChecks.RecordCountAsync()).ShouldBe(records);
    }

    internal static Task<RichSeedResult> RunAsync() =>
        RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Settings, CancellationToken.None);

    private static async Task<(int People, int Accounts, int Transactions, int Prices, int Rates)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.DomainUsers.CountAsync(), await db.Accounts.CountAsync(), await db.Transactions.CountAsync(),
            await db.InstrumentPrices.CountAsync(), await db.FxRates.CountAsync());
    }
}
