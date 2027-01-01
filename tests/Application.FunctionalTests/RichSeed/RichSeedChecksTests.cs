using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-seed-outside-development R1, R3: the checks before the first write, one at a time on a database that fails it.
// A failed check ends the run with code 1, its log names what is missing, and nothing is written.
[Parallelizable]
public class RichSeedChecksTests : TestBase
{
    private const string Strong = "Showcase-Seed-2026";

    [Test]
    public async Task OutsideDevelopment_PasswordUnset_Fails()
    {
        await SeedTheDevelopmentDatabaseAsync();

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: false, password: null);

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("RichSeed:Password is not set"));
    }

    [Test]
    public async Task OutsideDevelopment_PasswordThatFailsARule_Fails_NamingTheRuleNotTheValue()
    {
        await SeedTheDevelopmentDatabaseAsync();

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: false, password: "weakpass");

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("PasswordRequiresUpper"));
        logs.ShouldAllBe(line => !line.Contains("weakpass"));
    }

    [Test]
    public async Task NoActiveSystemAdmin_Fails()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.DomainUsers.Where(row => row.Role == UserRole.SystemAdmin)
            .ExecuteUpdateAsync(row => row.SetProperty(person => person.Status, UserStatus.Disabled)));

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: true);

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("no Active SystemAdmin"));
    }

    [Test]
    public async Task DemoTenantDisabled_Fails()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.Tenants.Where(row => row.Code == DemoCatalog.TenantCode)
            .ExecuteUpdateAsync(row => row.SetProperty(tenant => tenant.IsActive, false)));

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: true);

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("tenant demo is disabled"));
    }

    [Test]
    public async Task DemoTenantWithoutABrokerConnection_Fails()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.Tenants.Where(row => row.Code == DemoCatalog.TenantCode)
            .ExecuteUpdateAsync(row => row.SetProperty(tenant => tenant.BrokerConnection, (string?)null)));

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: true);

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("tenant demo has no broker connection"));
    }

    [Test]
    public async Task DemoTenantWithACloseDate_Fails()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.Tenants.Where(row => row.Code == DemoCatalog.TenantCode)
            .ExecuteUpdateAsync(row => row.SetProperty(tenant => tenant.ClosedThrough, new DateOnly(2025, 3, 31))));

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: true);

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("tenant demo is closed through 2025-03-31"));
    }

    [Test]
    public async Task NoDemoTenant_AndNoBrokerConnectionOnTheHost_Fails()
    {
        // Rates only: the demo seed would create the tenant without a broker connection.
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            await TestSeed.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), CancellationToken.None);
        }

        FunctionalTestSetup.WebApiServices.GetRequiredService<Broker.FakeBrokerConnections>().Unconfigured = true;

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: true);

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("no broker connection named simulator"));
    }

    [Test]
    public async Task NoDemoTenant_WithABrokerConnectionOnTheHost_PassesThatCheck()
    {
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            await TestSeed.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), CancellationToken.None);
        }

        var result = await RichSeedChecks.RunAsync(
            FunctionalTestSetup.WebApiServices, isDevelopment: true, Settings(null), Today, CancellationToken.None);

        result.Problems.ShouldBeEmpty();
        result.Passed.ShouldBeTrue();
    }

    [Test]
    public async Task ARateToOrFromUsdMissingBeforeTheRunDay_Fails()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.FxRates.Where(row => row.BaseCurrency == "JPY" && row.QuoteCurrency == "USD").ExecuteDeleteAsync());
        // A rate of the run day itself does not count.
        await UpdateAsync(async db =>
        {
            db.FxRates.Add(new FxRate
            {
                BaseCurrency = "JPY", QuoteCurrency = "USD", Rate = 0.0066m, AsOfDate = Today, Source = "Frankfurter",
                FetchedAt = DateTimeOffset.UtcNow
            });
            return await db.SaveChangesAsync();
        });

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: true);

        logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("no rate from JPY to USD"));
        logs.ShouldNotContain(line => line.Contains("no rate from USD to JPY"));
    }

    // rich-seed-fund-tax R2: with this treatment no income of the fund of the seed would be complete.
    [Test]
    public async Task AnInstrumentOfTheFund_WithATreatmentThatGivesNoCompleteIncome_Fails_NamingItAndTheTaxYear()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.InstrumentFifTreatments
            .Where(row => db.Instruments.Any(instrument => instrument.Id == row.InstrumentId && instrument.Symbol == "AAPL"))
            .ExecuteUpdateAsync(row => row.SetProperty(treatment => treatment.Treatment, FifTreatment.AttributingNoFdr)));

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: true);

        foreach (var taxYear in new[] { TaxYear.OfDay(Today.AddDays(-120)), TaxYear.OfDay(Today) }.Distinct())
        {
            logs.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains("AAPL") && line.Contains("AttributingNoFdr")
                                       && line.Contains($"tax year {taxYear}"));
        }

        logs.ShouldNotContain(line => line.Contains("MSFT"));
    }

    [Test]
    public async Task AnInstrumentOfTheFund_ThatNobodyClassified_Fails()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.InstrumentFifTreatments
            .Where(row => db.Instruments.Any(instrument => instrument.Id == row.InstrumentId && instrument.Symbol == "MEL"))
            .ExecuteDeleteAsync());

        var result = await RichSeedChecks.RunAsync(
            FunctionalTestSetup.WebApiServices, isDevelopment: true, Settings(null), Today, CancellationToken.None);

        result.Passed.ShouldBeFalse();
        result.Problems.ShouldContain(problem => problem.Contains("MEL") && problem.Contains("NotClassified"));
    }

    [Test]
    public async Task EveryFailedCheck_IsReported_NotOnlyTheFirst()
    {
        await SeedTheDevelopmentDatabaseAsync();
        await UpdateAsync(db => db.DomainUsers.Where(row => row.Role == UserRole.SystemAdmin)
            .ExecuteUpdateAsync(row => row.SetProperty(person => person.Status, UserStatus.Disabled)));
        await UpdateAsync(db => db.FxRates.Where(row => row.BaseCurrency == "USD" && row.QuoteCurrency == "AUD").ExecuteDeleteAsync());

        var logs = await RunAndExpectNothingWrittenAsync(isDevelopment: false, password: null);

        logs.ShouldContain(line => line.Contains("RichSeed:Password is not set"));
        logs.ShouldContain(line => line.Contains("no Active SystemAdmin"));
        logs.ShouldContain(line => line.Contains("no rate from USD to AUD"));
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static RichSeedSettings Settings(string? password) => new(RichSeedSettings.DefaultSeed, 0.125m, password);

    /// <summary>The demo firm and TestSeed, as webapi writes them on a Development start: every check passes on it.</summary>
    private static async Task SeedTheDevelopmentDatabaseAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await DevelopmentIdentitySeeder.SeedFirmsAsync(scope.ServiceProvider, CancellationToken.None);
        await TestSeed.SeedAsync(scope.ServiceProvider, CancellationToken.None);
    }

    private static async Task<IReadOnlyList<string>> RunAndExpectNothingWrittenAsync(bool isDevelopment, string? password = Strong)
    {
        var before = await CountsAsync();
        var logs = new CapturedLogs(FunctionalTestSetup.WebApiServices);

        var result = await RichSeedRunner.RunAsync(logs.Services, isDevelopment, Settings(password), CancellationToken.None);

        result.ShouldBe(RichSeedResult.Failed);
        RichSeedRunner.ExitCode(result).ShouldBe(1);
        (await CountsAsync()).ShouldBe(before);
        return logs.Lines;
    }

    private static async Task UpdateAsync(Func<ApplicationDbContext, Task<int>> update)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await update(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static async Task<int[]> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return
        [
            await db.Tenants.CountAsync(),
            await db.DomainUsers.CountAsync(),
            await db.Instruments.CountAsync(),
            await db.InstrumentPrices.CountAsync(),
            await db.FxRates.CountAsync(),
            await db.ClientMoneyAccounts.CountAsync(),
            await db.Accounts.CountAsync(),
            await db.Transactions.CountAsync()
        ];
    }
}
