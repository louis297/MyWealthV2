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

        try
        {
            // R4: once per database.
            if (await IsSeededAsync(services, cancellationToken))
            {
                logger.LogInformation("Rich seed: already seeded");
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
            await EnsureBaseAsync(services, checks.Password!, cancellationToken);
            logger.LogInformation("Rich seed: seed base done, the demo seed, its people and the firm settings");

            var people = RichSeedPeople.Plan(settings);
            var directory = await RichSeedPeopleStep.RunAsync(services, people, checks.Password!, cancellationToken);
            logger.LogInformation(
                "Rich seed: people done, {Advisers} Advisers and {Customers} Customers",
                people.Advisers.Count, people.Customers.Count);

            // Rich-seed-outside-development R18: no live price series means the price job has not stored its history yet.
            var market = await RichSeedMarketStep.RunAsync(services, settings, window, cancellationToken);
            logger.LogInformation(
                "Rich seed: prices and rates done, {From} to {To}; price series {LivePrices} live and {FullPrices} written in full; rate series {LiveRates} live and {FullRates} written in full",
                window.From, window.To, market.LivePrices, market.FullPrices, market.LiveRates, market.FullRates);

            var external = await RichSeedExternalStep.RunAsync(services, settings, window, people, directory, cancellationToken);
            logger.LogInformation(
                "Rich seed: External accounts done, {Accounts} accounts and {Entries} entries",
                external.Accounts.Count, external.Entries.Count);

            var custodial = await RichSeedCustodial.RunAsync(services, settings, window, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: Custodial accounts done, the ledger check agrees");

            await RichSeedRequests.RunAsync(services, settings, custodial, directory, cancellationToken);
            logger.LogInformation("Rich seed: bank account checks, withdrawals, adjustments and in-kind transfers done");

            await RichSeedTrading.RunAsync(services, settings, custodial, directory, cancellationToken);
            logger.LogInformation("Rich seed: portfolios, rebalances and orders done");

            await RichSeedFirmWork.RunAsync(services, settings, window, people, directory, cancellationToken);
            logger.LogInformation("Rich seed: migration batches, corporate actions, reports, an account closure and reconciliations done");

            await RichSeedClose.RunAsync(services, window, directory, cancellationToken);
            logger.LogInformation("Rich seed: period closed through {CloseThrough}; valuation, interest and advisory fee runs done", RichSeedClose.CloseThrough(window.RunDay));

            logger.LogInformation("Rich seed: done");
            return RichSeedResult.Seeded;
        }
        catch (Exception exception)
        {
            // R4: the steps write in their own transactions, so a failure can leave part of the data.
            logger.LogError(exception, "Rich seed failed. Part of its data may be written; recreate the local database before running it again.");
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
