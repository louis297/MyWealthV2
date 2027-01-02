using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.RichSeed;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using Seeder = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.ShowcaseSeed;

using static TestApp;

/// <summary>
/// Rich-seed-outside-development §10.1: one whole run at a small scale outside Development, on a database shaped like
/// the showcase after its first deploy: a bootstrap SystemAdmin, the demo seed with no people, real-shaped prices for the
/// USD, AUD, EUR and GBP instruments with holiday gaps, and rates for the thirty pairs. It is the only
/// test of the path the VPS takes and takes minutes, so it runs only when Application.FunctionalTests runs in full: its
/// namespace, class and test names do not contain the partition name of the rich seed, and no partition names it.
/// </summary>
[Parallelizable]
public class ShowcaseSeedWholeRunTests : TestBase
{
    private const string Password = "Showcase-Seed-2026";
    private const string OwnerEmail = "owner@example.com";

    private static readonly RichSeedSettings Settings = RichSeedWholeRunTests.Settings with { Password = Password };

    /// <summary>The first weekday from the 15th day of the seed window on, so that the seed has days to write before it on every run
    /// day.</summary>
    private static readonly DateOnly HistoryFrom = Enumerable.Range(14, 3).Select(SeedWindow.StartingAt(DateTimeOffset.UtcNow).DayAt)
        .First(RichSeedMarket.IsWeekday);

    /// <summary>Weekdays of the history, counted from its first day, on which the markets and the rates source were closed, so the
    /// stored history has gaps.</summary>
    private static readonly int[] Holidays = [11, 65, 66, 234];

    private static readonly Dictionary<string, decimal> UsdRates = new(StringComparer.Ordinal)
    {
        ["USD"] = 1m, ["NZD"] = 1.72m, ["AUD"] = 1.53m, ["EUR"] = 0.92m, ["GBP"] = 0.79m, ["JPY"] = 151m
    };

    [Test]
    public async Task OnAProductionShapedDatabase_SeedsWithTheOperatorsPassword_KeepsRealPrices_AndASecondRunWritesNothing()
    {
        await ShapeLikeTheShowcaseAsync();
        var real = await RealRowsAsync();
        var demo2 = await RichSeedPeopleChecks.EmailsOfAsync(DevelopmentIdentitySeeder.SecondTenantCode);

        (await RunAsync()).ShouldBe(RichSeedResult.Seeded);

        // What a Development run checks, on this database.
        await RichSeedPeopleChecks.Run_CreatesThePlannedAdvisersAndCustomersInTenantDemo();
        await RichSeedPeopleChecks.Run_SavesThePlannedTaxProfiles();
        await RichSeedPeopleChecks.Run_IsWrittenByTheDemoTenantAdmin();
        await RichSeedExternalChecks.Run_OpensThePlannedAccounts_AsTheirAdvisers();
        await RichSeedExternalChecks.Run_CreatesOneTransactionPerPlannedEntry_AndTheReversals();
        await RichSeedExternalChecks.Run_EachLateStockIn_CausesALedgerReplayOfItsHolding();
        await RichSeedExternalChecks.Run_TransactionsAreEnteredByTheAccountsAdviser();
        await RichSeedCustodialChecks.Run_OpensCustodialAccounts_InTheFirstHalfOfTheWindow();
        await RichSeedCustodialChecks.Run_GivesEachCustodialAccountAFundedHistoryInTheWindow();
        await RichSeedCustodialChecks.Run_KeepsEachHoldingRowEqualToItsLegs();
        await RichSeedCustodialChecks.Run_LeavesALedgerThatAgrees();
        await RichSeedCustodialChecks.Run_StartsAnInterestScheduleOnTheFirstDayOfTheWindow_ForEachClientMoneyCurrency();
        await RichSeedRunsChecks.Run_ClosesThePeriod_WithTheNoteRichSeed_AsTheDemoTenantAdmin();
        await RichSeedRunsChecks.Run_StoresEveryPastDayOfEachRichCustodialAccount();
        await RichSeedRunsChecks.Run_StoresTheClosedDaysOfTheRichExternalAccounts();
        await RichSeedRequestsChecks.Run_LeavesBankAccountChecksInEachStatus();
        await RichSeedRequestsChecks.Run_LeavesWithdrawalsInEachStatus_RequestedByAnAdviser_DecidedByTheTenantAdmin();
        await RichSeedRequestsChecks.Run_LeavesAdjustmentsInEachStatus_ApprovedByTheSecondTenantAdmin();
        await RichSeedRequestsChecks.Run_LeavesInKindTransfersInEachStatus();
        await RichSeedTradingChecks.Run_AssignsTheCustodialAccountsToTwoPortfolios();
        await RichSeedTradingChecks.Run_LeavesARebalanceProposed_OneCancelled_AndOneConfirmed();
        await RichSeedTradingChecks.Run_PlacesAnOrderByHand_AndCancelsAnother();
        await RichSeedFirmWorkChecks.Run_LeavesMigrationBatchesDraftSubmittedAndCancelled();
        await RichSeedFirmWorkChecks.Run_LeavesACorporateActionAnnouncedByHand_AndOneCancelled();
        await RichSeedFirmWorkChecks.Run_RequestsThreeReports_AndSchedulesOne();
        await RichSeedFirmWorkChecks.Run_TurnsTheStatementOnForOneCustomer_AndSchedulesItForEveryCustomer();
        await RichSeedFirmWorkChecks.Run_ClosesACustodialAccountWithAnAccountClosure();
        await RichSeedFirmWorkChecks.Run_ReconcilesEachClientMoneyAndSafekeepingAccount();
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

        // R2: every seeded person signs in with the operator's password, none with the Development password.
        await EveryoneSignsInWithTheOperatorsPasswordOnlyAsync();

        // R10: the runs name the bootstrap SystemAdmin.
        await RichSeedRunsChecks.Run_StartsAValuationRunForEachQuarterEndAndTwoThroughTheLastFinalDay_AndTheOtherRunsOnce_AsTheSystemAdmin(OwnerEmail);

        await RichSeedFundTaxChecks.AFurtherRunThroughTheSameDay_StoresNothingOfTheFund(OwnerEmail);

        // R13, R16: the real rows are kept, no Seed row lies after a live series' first real row, and every row the
        // seed wrote has the source Seed.
        (await RealRowsAsync()).ShouldBe(real);
        await NoSeedRowAfterTheFirstRealRowAsync();
        await EverySeriesHasAPriceOrRateForTheWholeWindowAsync();

        // Tenants R17: demo2 does not exist here, and nothing creates it.
        demo2.ShouldBeEmpty();
        (await RichSeedPeopleChecks.EmailsOfAsync(DevelopmentIdentitySeeder.SecondTenantCode)).ShouldBeEmpty();

        // Rich-demo-seed R4: a second run finds the marker and writes nothing.
        var before = await CountsAsync();
        var fundTax = await RichSeedFundTaxChecks.CountsAsync();
        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);
        (await CountsAsync()).ShouldBe(before);
        (await RichSeedFundTaxChecks.CountsAsync()).ShouldBe(fundTax);
    }

    private static Task<RichSeedResult> RunAsync() =>
        Seeder.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: false, Settings, CancellationToken.None);

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>
    /// The showcase after its first deploy and before the rich seed: the bootstrap SystemAdmin in place of the Development
    /// one, the demo seed (deployment.md §12 step 14), and the history the price job and the FX jobs stored.
    /// </summary>
    private static async Task ShapeLikeTheShowcaseAsync()
    {
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var development = await db.DomainUsers.Where(person => person.Email == DevelopmentIdentitySeeder.SystemAdminEmail).ToListAsync();
            var identityIds = development.Select(person => person.IdentityUserId).ToList();
            await db.DomainUsers.Where(person => person.Email == DevelopmentIdentitySeeder.SystemAdminEmail).ExecuteDeleteAsync();
            await db.Users.Where(user => identityIds.Contains(user.Id)).ExecuteDeleteAsync();

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [SystemAdminBootstrap.EmailKey] = OwnerEmail,
                    [SystemAdminBootstrap.PasswordKey] = "Owner-Admin-2026"
                })
                .Build();
            await SystemAdminBootstrap.RunAsync(scope.ServiceProvider, configuration, CancellationToken.None);
        }

        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            await DemoTenantSeed.RunAsync(scope.ServiceProvider, CancellationToken.None);
        }

        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == DemoCatalog.TenantCode);
            var instruments = await db.Instruments.AsNoTracking()
                .Where(row => row.TenantId == demo.Id && new[] { "USD", "AUD", "EUR", "GBP" }.Contains(row.QuoteCurrency))
                .ToListAsync();
            instruments.Count.ShouldBe(12);
            foreach (var instrument in instruments)
            {
                var opening = RichSeedMarket.OpeningPrice(instrument.Symbol, null)!.Value;
                foreach (var (day, index) in MarketDays().Select((day, index) => (day, index)))
                {
                    db.InstrumentPrices.Add(new InstrumentPrice
                    {
                        InstrumentId = instrument.Id,
                        Price = decimal.Round(opening * (1m + 0.0005m * (index % 40)), 2),
                        AsOfDate = day,
                        Source = "EODHD",
                        FetchedAt = new DateTimeOffset(day.AddDays(1).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero)
                    });
                }
            }

            foreach (var (from, fromRate) in UsdRates)
            {
                foreach (var (to, toRate) in UsdRates.Where(pair => pair.Key != from))
                {
                    foreach (var day in MarketDays())
                    {
                        db.FxRates.Add(new FxRate
                        {
                            BaseCurrency = from,
                            QuoteCurrency = to,
                            Rate = decimal.Round(toRate / fromRate, 8),
                            AsOfDate = day,
                            Source = "Frankfurter",
                            FetchedAt = new DateTimeOffset(day.ToDateTime(new TimeOnly(16, 0)), TimeSpan.Zero)
                        });
                    }
                }
            }

            await db.SaveChangesAsync();
        }
    }

    /// <summary>Weekdays from the first day of the history to the day before the run day, without the holidays.</summary>
    private static IEnumerable<DateOnly> MarketDays() =>
        Enumerable.Range(0, Today.DayNumber - HistoryFrom.DayNumber).Select(HistoryFrom.AddDays).Where(RichSeedMarket.IsWeekday)
            .Where((_, index) => !Holidays.Contains(index));

    private static async Task<(int Prices, int Rates)> RealRowsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // Without the price rows of the unit of a managed fund: the platform writes them (fund-units R24), and no job feeds them.
        return (await db.InstrumentPrices.CountAsync(row => row.Source != RichSeedMarket.Source
                && !db.Instruments.Any(unit => unit.Id == row.InstrumentId && unit.ManagedFundId != null)),
            await db.FxRates.CountAsync(row => row.Source != RichSeedMarket.Source));
    }

    private static async Task EveryoneSignsInWithTheOperatorsPasswordOnlyAsync()
    {
        var plan = RichSeedPeople.Plan(Settings);
        var emails = SeedBase.People.Select(person => person.Email)
            .Concat(plan.Advisers.Select(adviser => adviser.Email))
            .Concat(plan.Customers.Select(customer => customer.Email))
            .Concat(RichSeedFundTaxPlan.Investors.Select(investor => investor.Customer.Email))
            .ToList();
        emails.ShouldContain("rich-customer-01@localhost");
        foreach (var email in emails)
        {
            (await CheckPasswordAsync(email, Password, DemoCatalog.TenantCode)).ShouldBeTrue(email);
            (await CheckPasswordAsync(email, DevelopmentIdentitySeeder.AdviserPassword, DemoCatalog.TenantCode)).ShouldBeFalse(email);
        }
    }

    private static async Task NoSeedRowAfterTheFirstRealRowAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // Without the price rows of a unit, as above.
        var prices = await db.InstrumentPrices.AsNoTracking()
            .Where(row => !db.Instruments.Any(unit => unit.Id == row.InstrumentId && unit.ManagedFundId != null))
            .GroupBy(row => row.InstrumentId)
            .Select(group => new
            {
                FirstReal = group.Where(row => row.Source != RichSeedMarket.Source).Min(row => (DateOnly?)row.AsOfDate),
                LastSeed = group.Where(row => row.Source == RichSeedMarket.Source).Max(row => (DateOnly?)row.AsOfDate)
            })
            .ToListAsync();
        prices.Count(series => series.FirstReal != null).ShouldBe(12);
        prices.Where(series => series.FirstReal != null).ShouldAllBe(series => series.LastSeed != null && series.LastSeed < series.FirstReal);

        var rates = await db.FxRates.AsNoTracking()
            .GroupBy(row => new { row.BaseCurrency, row.QuoteCurrency })
            .Select(group => new
            {
                FirstReal = group.Where(row => row.Source != RichSeedMarket.Source).Min(row => (DateOnly?)row.AsOfDate),
                LastSeed = group.Where(row => row.Source == RichSeedMarket.Source).Max(row => (DateOnly?)row.AsOfDate)
            })
            .ToListAsync();
        rates.Count.ShouldBe(30);
        rates.ShouldAllBe(series => series.FirstReal == HistoryFrom && series.LastSeed != null && series.LastSeed < HistoryFrom);
    }

    /// <summary>R14: the NZD and JPY instruments, which no job feeds here, are written in full from their opening price.</summary>
    private static async Task EverySeriesHasAPriceOrRateForTheWholeWindowAsync()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var symbol in new[] { "AIA", "FPH", "MEL", "7203", "6758", "9984" })
        {
            var days = await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.AsOfDate >= window.From && row.AsOfDate <= window.To
                    && db.Instruments.Any(instrument => instrument.Id == row.InstrumentId && instrument.Symbol == symbol))
                .Select(row => new { row.AsOfDate, row.Source })
                .ToListAsync();
            days.Count.ShouldBe(Enumerable.Range(0, SeedWindow.Length).Select(window.DayAt).Count(RichSeedMarket.IsWeekday), symbol);
            days.ShouldAllBe(row => row.Source == RichSeedMarket.Source);
        }
    }

    private static async Task<(int People, int Accounts, int Transactions, int Prices, int Rates)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.DomainUsers.CountAsync(), await db.Accounts.CountAsync(), await db.Transactions.CountAsync(),
            await db.InstrumentPrices.CountAsync(), await db.FxRates.CountAsync());
    }
}
