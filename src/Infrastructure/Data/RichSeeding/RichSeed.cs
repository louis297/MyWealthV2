using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>What one run of the rich seed did (rich-demo-seed R1–R4). The host maps it to its exit code.</summary>
public enum RichSeedResult
{
    Failed = 0,
    Seeded = 1,
    AlreadySeeded = 2
}

/// <summary>
/// Rich-demo-seed: the platform side of the rich seed, <c>webapi --seed-rich</c>, that fills tenant <c>demo</c> with a
/// year of data. It runs in any environment (rich-seed-outside-development R1) and checks what it needs before its first
/// write (R3).
/// </summary>
public static class RichSeed
{
    public const string Argument = "--seed-rich";

    /// <summary>R4: the marker. Its presence in tenant <c>demo</c> means the rich seed has run on this database.</summary>
    public const string MarkerEmail = "rich-adviser-1@localhost";

    /// <summary>R1: only when the first argument is exactly <see cref="Argument"/>.</summary>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], Argument, StringComparison.Ordinal);

    /// <summary>R1, R4: <see cref="RichSeedResult.Seeded"/> and <see cref="RichSeedResult.AlreadySeeded"/> exit with 0, anything else with 1.</summary>
    public static int ExitCode(RichSeedResult result) =>
        result is RichSeedResult.Seeded or RichSeedResult.AlreadySeeded ? 0 : 1;

    public static async Task<RichSeedResult> RunAsync(
        IServiceProvider services, bool isDevelopment, CancellationToken cancellationToken) =>
        await RunAsync(services, isDevelopment, settings: null, cancellationToken);

    /// <summary><paramref name="settings"/> null reads <c>RichSeed:Seed</c> and <c>RichSeed:Scale</c> (R6, R8).</summary>
    public static async Task<RichSeedResult> RunAsync(
        IServiceProvider services, bool isDevelopment, RichSeedSettings? settings, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(RichSeed).FullName!);
        var step = "checks";

        try
        {
            // R4: the full run once per database. Market-data-on-demand R1: a later run is a top-up run, which makes no
            // check, reads no password and writes prices and rates only.
            if (await IsSeededAsync(services, cancellationToken))
            {
                step = "top-up";
                settings ??= RichSeedSettings.From(services.GetRequiredService<IConfiguration>());
                var topUp = await RichSeedTopUp.RunAsync(services, settings, cancellationToken);
                logger.LogInformation(
                    "Rich seed: already seeded. Top-up: {PriceSeries} price series, {PriceRows} rows; {RateSeries} rate series, {RateRows} rows",
                    topUp.PriceSeries, topUp.PriceRows, topUp.RateSeries, topUp.RateRows);

                // Due-diligence-decision §9.1: a database seeded before records existed gets them once.
                step = "top-up due diligence";
                var records = await RichSeedDueDiligence.TopUpAsync(services, settings, cancellationToken);
                logger.LogInformation("Rich seed: top-up wrote {Records} due diligence records", records);
                return RichSeedResult.AlreadySeeded;
            }

            settings ??= RichSeedSettings.From(services.GetRequiredService<IConfiguration>());
            var window = SeedWindow.StartingAt(services.GetRequiredService<TimeProvider>().GetUtcNow());

            // Rich-seed-outside-development R3: every failed check is logged, and nothing is written.
            var checks = await RichSeedChecks.RunAsync(services, isDevelopment, settings, window.RunDay, cancellationToken);
            if (!checks.Passed)
            {
                foreach (var problem in checks.Problems)
                {
                    logger.LogError("Rich seed: {Problem}", problem);
                }

                logger.LogError("Rich seed: nothing was written.");
                return RichSeedResult.Failed;
            }

            logger.LogInformation("Rich seed: seed {Seed}, scale {Scale}", settings.Seed, settings.Scale);

            // Rich-seed-outside-development R4, R5: what the seed stands on, written only where missing.
            step = "seed base";
            await EnsureBaseAsync(services, checks.Password!, cancellationToken);
            logger.LogInformation("Rich seed: seed base done, the demo seed, its people and the firm settings");

            step = "people";
            var people = RichSeedPeople.Plan(settings);
            var directory = await RichSeedPeopleStep.RunAsync(services, people, checks.Password!, cancellationToken);
            logger.LogInformation(
                "Rich seed: people done, {Advisers} Advisers and {Customers} Customers",
                people.Advisers.Count, people.Customers.Count);

            step = "prices and rates";
            // Rich-seed-outside-development R18: no live price series means the price job has not stored its history yet.
            var market = await RichSeedMarketStep.RunAsync(services, settings, window, cancellationToken);
            logger.LogInformation(
                "Rich seed: prices and rates done, {From} to {To}; price series {LivePrices} live and {FullPrices} written in full; rate series {LiveRates} live and {FullRates} written in full",
                window.From, window.RunDay, market.LivePrices, market.FullPrices, market.LiveRates, market.FullRates);

            step = "External accounts";
            var external = await RichSeedExternalStep.RunAsync(services, settings, window, people, directory, cancellationToken);
            logger.LogInformation(
                "Rich seed: External accounts done, {Accounts} accounts and {Entries} entries",
                external.Accounts.Count, external.Entries.Count);

            // Due-diligence-decision §9.1: a Custodial account opens only for a Customer whose record is approved.
            step = "due diligence";
            await RichSeedDueDiligence.RunAsync(services, settings, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: due diligence records approved for the Customers of the Custodial accounts, and the other states written");

            step = "Custodial accounts";
            var custodial = await RichSeedCustodial.RunAsync(services, settings, window, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: Custodial accounts done, the ledger check agrees");

            // Rich-demo-seed R39: on a full run only.
            step = "fact finds and risk profiles";
            await RichSeedAdvice.RunAsync(services, settings, window, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: fact finds and risk profile assessments of the Customers of the Custodial accounts done");

            step = "requests";
            await RichSeedRequests.RunAsync(services, settings, custodial, directory, cancellationToken);
            logger.LogInformation("Rich seed: bank account checks, withdrawals, adjustments and in-kind transfers done");

            step = "trading";
            await RichSeedTrading.RunAsync(services, settings, custodial, directory, cancellationToken);
            logger.LogInformation("Rich seed: portfolios, rebalances and orders done");

            // Rich-demo-seed R40: after the assignments, which two of the advice links name.
            step = "advice records";
            await RichSeedAdviceRecords.RunAsync(services, window, custodial, directory, cancellationToken);
            logger.LogInformation("Rich seed: advice records and advice links done");

            // Rich-demo-seed R42: after the advice of the same Customers, which was given on earlier days.
            step = "disclosure";
            await RichSeedDisclosure.RunAsync(services, custodial, directory, cancellationToken);
            logger.LogInformation("Rich seed: disclosure statement, adviser statements and disclosure lines done");

            // Rich-demo-seed R43: on a full run only, after the portfolios, which none of its accounts gets, and before the firm
            // work, which reconciles the fund's accounts at the bank and at the custodian too.
            step = "managed fund";
            await RichSeedFundTax.InvestorsAsync(services, settings, directory, checks.Password!, cancellationToken);
            logger.LogInformation(
                "Rich seed: {Customers} Customers more, the unit holders of the managed fund, done, each with an approved record",
                RichSeedFundTaxPlan.Investors.Count);
            var managedFund = await RichSeedManagedFund.RunAsync(services, settings, window, people, directory, cancellationToken);
            await RichSeedFundTax.TaxDetailsAsync(services, window, people, managedFund, directory, cancellationToken);
            await RichSeedFundTax.TargetMixAsync(services, managedFund, directory, cancellationToken);
            logger.LogInformation(
                "Rich seed: a managed fund with a past done, the ledger check agrees; the tax details of its unit holders and its target mix are stored");

            step = "firm work";
            await RichSeedFirmWork.RunAsync(services, settings, window, people, directory, custodial, cancellationToken);
            logger.LogInformation("Rich seed: migration batches, corporate actions, reports, an account closure and reconciliations done");

            // Due-diligence-decision §9.1: after the work in progress, one Customer restricted and another restricted and lifted.
            step = "restrictions";
            await RichSeedDueDiligence.RestrictAsync(services, settings, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: restrictions done");

            // Due-diligence-review §9.1: four approved Customers due for review, and the match of the restricted one.
            step = "review";
            await RichSeedDueDiligence.ReviewAsync(services, settings, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: review reasons done");

            // Due-diligence-entities §9.1: a trust and a company approved, and a trust in preparation.
            step = "companies and trusts";
            var entities = await RichSeedDueDiligence.EntitiesAsync(services, checks.Password!, cancellationToken);
            logger.LogInformation("Rich seed: {Records} records of a company and of trusts done", entities);

            // Due-diligence-file-and-register §9.1: an end of a business relationship in force, and one withdrawn.
            step = "ends of a business relationship";
            var ends = await RichSeedDueDiligence.RelationshipEndsAsync(services, cancellationToken);
            logger.LogInformation("Rich seed: {Ends} ends of a business relationship done", ends);

            step = "close and runs";
            await RichSeedClose.RunAsync(services, window, directory, cancellationToken);
            logger.LogInformation("Rich seed: period closed through {CloseThrough}; valuation, interest and advisory fee runs done", RichSeedClose.CloseThrough(window.RunDay));

            step = "work in progress of the managed fund";
            await RichSeedManagedFund.WorkInProgressAsync(services, settings, window, managedFund, directory, cancellationToken);
            logger.LogInformation("Rich seed: pending settings and rate, expenses, applications and a redemption of the managed fund done");

            // Rich-seed-fund-tax R17 to R21: each reads what the runs stored.
            step = "tax and limits of the managed fund";
            await RichSeedFundTax.AfterTheRunsAsync(services, window, managedFund, directory, cancellationToken);
            logger.LogInformation(
                "Rich seed: fund update settings, an Inland Revenue file, a recorded breach, a pricing error and four report requests of the managed fund done");

            // Account-monitoring §9.1: alerts in their states and a suspicion record, then checkedThrough at the end of the seed.
            step = "account monitoring";
            await RichSeedDueDiligence.MonitoringAsync(services, settings, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: alerts and a suspicion record done; the demo Tenant is checked through the end of the seed");

            logger.LogInformation("Rich seed: done");
            return RichSeedResult.Seeded;
        }
        catch (Exception exception) when (step == "top-up")
        {
            // Market-data-on-demand R6: the rows of a top-up are written in one transaction, so a failure wrote nothing.
            logger.LogError(exception, "Rich seed: top-up failed");
            return RichSeedResult.Failed;
        }
        catch (Exception exception)
        {
            // R4, rich-seed-outside-development R20: the steps write in their own transactions, so a failure can leave
            // part of the data, and nothing deletes it.
            logger.LogError(
                exception,
                "Rich seed failed in the step {Step}. Part of its data may be written; restore the backup taken before the run, or recreate a local database, before running it again.",
                step);
            return RichSeedResult.Failed;
        }
    }

    /// <summary>
    /// Rich-seed-outside-development R4–R7: the demo seed, in its own transaction, then the people and firm settings of
    /// the seed base with <paramref name="password"/>. Each writes only what is missing.
    /// </summary>
    public static async Task EnsureBaseAsync(IServiceProvider services, string password, CancellationToken cancellationToken)
    {
        await using (var scope = services.CreateAsyncScope())
        {
            await DemoTenantSeed.RunAsync(scope.ServiceProvider, cancellationToken);
        }

        await using (var scope = services.CreateAsyncScope())
        {
            await SeedBase.EnsurePeopleAsync(scope.ServiceProvider, password, cancellationToken);
        }

        await using (var scope = services.CreateAsyncScope())
        {
            await SeedBase.EnsureFirmSettingsAsync(scope.ServiceProvider, cancellationToken);
        }
    }

    private static async Task<bool> IsSeededAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.AsNoTracking()
            .AnyAsync(
                person => person.Email == MarkerEmail
                    && db.Tenants.Any(tenant => tenant.Id == person.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode),
                cancellationToken);
    }
}
