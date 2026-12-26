using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Simulator.Bank;
using MyWealthV2.Simulator.Data;
using MyWealthV2.Simulator.Market;
using MyWealthV2.Simulator.Seeding;
using MyWealthV2.Simulator.Tests.Control;

namespace MyWealthV2.Simulator.Tests.Seeding;

/// <summary>Rich-demo-seed R1, R27–R29 and rich-seed-outside-development R1, R19: the outside parties' side of the rich seed.</summary>
public class SimulatorRichSeedTests
{
    private static readonly Dictionary<string, string?> Standing = new()
    {
        ["Simulator:Bank:StandingAccounts:0:AccountNumber"] = "SIM-DEMO-USD",
        ["Simulator:Bank:StandingAccounts:0:Currency"] = "USD",
        ["Simulator:Bank:StandingAccounts:0:Name"] = "Demo Advisory Client Funds Trust Account",
        ["Simulator:Bank:StandingAccounts:1:AccountNumber"] = "SIM-DEMO-NZD",
        ["Simulator:Bank:StandingAccounts:1:Currency"] = "NZD",
        ["Simulator:Bank:StandingAccounts:1:Name"] = "Demo Advisory Client Funds Trust Account",
        ["Simulator:Bank:StandingAccounts:2:AccountNumber"] = "SIM-DEMO2-USD",
        ["Simulator:Bank:StandingAccounts:2:Currency"] = "USD",
        ["Simulator:Bank:StandingAccounts:2:Name"] = "Demo Advisory 2 Client Funds Trust Account",
        ["Simulator:Bank:StandingAccounts:3:AccountNumber"] = "SIM-DEMO-FUND-USD",
        ["Simulator:Bank:StandingAccounts:3:Currency"] = "USD",
        ["Simulator:Bank:StandingAccounts:3:Name"] = "Example Balanced Fund",
        ["Simulator:Bank:StandingAccounts:4:AccountNumber"] = "SIM-DEMO-FUND-NZD",
        ["Simulator:Bank:StandingAccounts:4:Currency"] = "NZD",
        ["Simulator:Bank:StandingAccounts:4:Name"] = "Example Balanced Fund",
        ["Simulator:Custodian:StandingAccounts:0:AccountNumber"] = "SIM-DEMO-CUSTODY-USD",
        ["Simulator:Custodian:StandingAccounts:0:Currency"] = "USD",
        ["Simulator:Custodian:StandingAccounts:0:Name"] = "Demo Advisory Nominees",
        ["Simulator:Custodian:StandingAccounts:0:IncomeAccountNumber"] = "SIM-DEMO-USD",
        ["Simulator:Custodian:StandingAccounts:1:AccountNumber"] = "SIM-DEMO-CUSTODY-NZD",
        ["Simulator:Custodian:StandingAccounts:1:Currency"] = "NZD",
        ["Simulator:Custodian:StandingAccounts:1:Name"] = "Demo Advisory Nominees",
        ["Simulator:Custodian:StandingAccounts:1:IncomeAccountNumber"] = "SIM-DEMO-NZD",
        ["Simulator:Custodian:StandingAccounts:2:AccountNumber"] = "SIM-DEMO-FUND-CUSTODY-USD",
        ["Simulator:Custodian:StandingAccounts:2:Currency"] = "USD",
        ["Simulator:Custodian:StandingAccounts:2:Name"] = "Example Balanced Fund",
        ["Simulator:Custodian:StandingAccounts:2:IncomeAccountNumber"] = "SIM-DEMO-FUND-USD",
        ["Simulator:Custodian:StandingAccounts:3:AccountNumber"] = "SIM-DEMO-FUND-CUSTODY-NZD",
        ["Simulator:Custodian:StandingAccounts:3:Currency"] = "NZD",
        ["Simulator:Custodian:StandingAccounts:3:Name"] = "Example Balanced Fund",
        ["Simulator:Custodian:StandingAccounts:3:IncomeAccountNumber"] = "SIM-DEMO-FUND-NZD",
        ["Simulator:Market:StandingInstruments:0:Symbol"] = "ACME.SIM",
        ["Simulator:Market:StandingInstruments:0:Name"] = "Acme Simulated Holdings",
        ["Simulator:Market:StandingInstruments:0:Currency"] = "USD",
        ["Simulator:Market:StandingInstruments:0:Price"] = "100.00",
        ["Simulator:Market:StandingInstruments:1:Symbol"] = "KIWI.SIM",
        ["Simulator:Market:StandingInstruments:1:Name"] = "Kiwi Simulated Fund",
        ["Simulator:Market:StandingInstruments:1:Currency"] = "NZD",
        ["Simulator:Market:StandingInstruments:1:Price"] = "5.00"
    };

    [Test]
    public void FirstArgument_IsDetected_AndNothingElse()
    {
        SimulatorRichSeed.IsRequested(["--seed-rich"]).ShouldBeTrue();
        SimulatorRichSeed.IsRequested(["--seed-rich", "--urls", "http://localhost:5000"]).ShouldBeTrue();
        SimulatorRichSeed.IsRequested([]).ShouldBeFalse();
        SimulatorRichSeed.IsRequested(["--urls", "--seed-rich"]).ShouldBeFalse();
        SimulatorRichSeed.IsRequested(["--seed-rich=true"]).ShouldBeFalse();
        SimulatorRichSeed.IsRequested(["--SEED-RICH"]).ShouldBeFalse();
    }

    [Test]
    public async Task Run_WritesTheOutsideItems_OnTheDemoAccounts_AndLogsItsRun()
    {
        using var host = await HostAsync("rich_seed_run");

        (await SimulatorRichSeed.RunAsync(host.Services, isDevelopment: true, CancellationToken.None))
            .ShouldBe(SimulatorRichSeedResult.Seeded);

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SimulatorDbContext>();
        var world = await db.Worlds.AsNoTracking().SingleAsync();
        foreach (var number in new[] { "SIM-DEMO-USD", "SIM-DEMO-NZD" })
        {
            var lines = await LinesOfAsync(db, number);
            lines.Count(line => line.Direction == BankLine.CreditDirection && line.Kind == BankLine.TransferKind && line.ReturnOfLineId == null)
                .ShouldBeGreaterThanOrEqualTo(4, $"receipts on {number}");
            lines.ShouldContain(line => line.Direction == BankLine.DebitDirection && line.Kind == BankLine.TransferKind
                && line.ReturnOfLineId == null && line.EndToEndId == null, $"a charge on {number}");
            lines.ShouldContain(line => line.Kind == BankLine.InterestKind, $"interest on {number}");
            lines.ShouldAllBe(line => line.OutsideId.Contains(world.WorldId.ToString("N")));
            var today = DateOnly.FromDateTime(world.Now(host.Clock.GetUtcNow()).UtcDateTime);
            lines.ShouldAllBe(line => line.ValueDate <= today && line.ValueDate >= today.AddDays(-30));
        }

        (await LinesOfAsync(db, "SIM-DEMO-USD")).ShouldContain(line => line.DeliverTwice);
        (await db.BankLines.AsNoTracking().AnyAsync(line => line.ReturnOfLineId != null)).ShouldBeTrue("a receipt was recalled");
        (await LinesOfAsync(db, "SIM-DEMO2-USD")).ShouldBeEmpty();

        // R27: the four accounts of the managed fund of R43 open at start and stay empty.
        foreach (var number in new[] { "SIM-DEMO-FUND-USD", "SIM-DEMO-FUND-NZD" })
        {
            (await db.BankAccounts.AsNoTracking().CountAsync(account => account.AccountNumber == number)).ShouldBe(1, number);
            (await LinesOfAsync(db, number)).ShouldBeEmpty(number);
        }

        foreach (var number in new[] { "SIM-DEMO-FUND-CUSTODY-USD", "SIM-DEMO-FUND-CUSTODY-NZD" })
        {
            (await db.CustodianAccounts.AsNoTracking().CountAsync(account => account.AccountNumber == number)).ShouldBe(1, number);
            (await db.CustodianMovements.AsNoTracking().CountAsync(movement => movement.AccountNumber == number)).ShouldBe(0, number);
        }

        foreach (var number in new[] { "SIM-DEMO-CUSTODY-USD", "SIM-DEMO-CUSTODY-NZD" })
        {
            (await db.CustodianMovements.AsNoTracking()
                    .CountAsync(movement => movement.AccountNumber == number))
                .ShouldBeGreaterThanOrEqualTo(2, $"movements on {number}");
        }

        var actions = await db.MarketCorporateActions.AsNoTracking().Select(action => action.Status).ToListAsync();
        actions.Count(status => status == MarketCorporateActionStatus.Announced).ShouldBe(2);
        actions.Count(status => status == MarketCorporateActionStatus.Cancelled).ShouldBe(1);

        // Due-diligence-screening §9.1: three invented entries; one has the legal name of a rich-seed Customer and another
        // date of birth, so that the provider's first answer for that Customer carries a hit to dismiss.
        var entries = await db.ScreeningEntries.AsNoTracking().OrderBy(entry => entry.Id).ToListAsync();
        entries.Count.ShouldBe(3);
        entries.ShouldAllBe(entry => entry.ListName.StartsWith("Sample") && entry.RemovedAt == null);
        entries.ShouldContain(entry => entry.FirstName == "Siobhán" && entry.FamilyName == "O'Connor" && entry.DateOfBirth != null);
        entries.Select(entry => entry.Kind).Distinct().Count().ShouldBe(2);

        // Due-diligence-identity-checks §9.1: identity records of three rich-seed Customers in two sample sources, one
        // with another date of birth, so that a check asked for by hand on a seeded host gets an answer to read.
        var records = await db.IdentityRecords.AsNoTracking().OrderBy(record => record.Id).ToListAsync();
        records.ShouldAllBe(record => record.Source.StartsWith("Sample") && record.RemovedAt == null);
        records.Select(record => record.Source).Distinct().Count().ShouldBe(2);
        records.Select(record => record.FamilyName).Distinct().ShouldBe(["Ngāwhika", "O'Connor", "Lee-Whitaker"], ignoreOrder: true);
        records.ShouldContain(record => record.FamilyName == "Ngāwhika" && record.DateOfBirth == new DateOnly(1968, 2, 10));
        records.ShouldContain(record => record.FamilyName == "Lee-Whitaker" && record.DateOfBirth == new DateOnly(1994, 11, 18));
        records.Where(record => record.FamilyName == "O'Connor").ShouldAllBe(record => record.DateOfBirth != new DateOnly(1953, 2, 5));
        records.ShouldContain(record => record.DocumentNumber != null);

        (await db.ControlLog.AsNoTracking()
                .Where(entry => entry.Action == SimulatorRichSeed.LogAction)
                .Select(entry => entry.Detail)
                .ToListAsync())
            .ShouldHaveSingleItem().ShouldContain(world.WorldId.ToString());
    }

    [Test]
    public async Task SecondRun_InTheSameWorld_WritesNothing_AndARunAfterAResetWritesAgain()
    {
        using var host = await HostAsync("rich_seed_twice");
        await SimulatorRichSeed.RunAsync(host.Services, isDevelopment: true, CancellationToken.None);
        var first = await CountsAsync(host);

        (await SimulatorRichSeed.RunAsync(host.Services, isDevelopment: true, CancellationToken.None))
            .ShouldBe(SimulatorRichSeedResult.AlreadySeeded);
        (await CountsAsync(host)).ShouldBe(first);

        using (var control = host.SessionClient())
        {
            (await control.PostJsonAsync("/control/reset", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await SimulatorRichSeed.RunAsync(host.Services, isDevelopment: true, CancellationToken.None))
            .ShouldBe(SimulatorRichSeedResult.Seeded);
        (await CountsAsync(host)).Lines.ShouldBe(first.Lines);
    }

    // rich-seed-outside-development R1: the argument is the only switch.
    [Test]
    public async Task OutsideDevelopment_WritesWhatADevelopmentRunWrites()
    {
        using var development = await HostAsync("rich_seed_development");
        using var production = await HostAsync("rich_seed_production");

        (await SimulatorRichSeed.RunAsync(development.Services, isDevelopment: true, CancellationToken.None))
            .ShouldBe(SimulatorRichSeedResult.Seeded);
        (await SimulatorRichSeed.RunAsync(production.Services, isDevelopment: false, CancellationToken.None))
            .ShouldBe(SimulatorRichSeedResult.Seeded);

        (await CountsAsync(production)).ShouldBe(await CountsAsync(development));
    }

    // rich-seed-outside-development R19: the standing accounts and instruments the seed names are checked before its
    // first write. A simulator whose .env gives them other numbers cannot run it.
    [TestCase("Simulator:Bank:StandingAccounts:0:AccountNumber", "SIM-OTHER-USD", "SIM-DEMO-USD")]
    [TestCase("Simulator:Custodian:StandingAccounts:1:AccountNumber", "SIM-OTHER-CUSTODY-NZD", "SIM-DEMO-CUSTODY-NZD")]
    [TestCase("Simulator:Market:StandingInstruments:1:Symbol", "KIWI2.SIM", "KIWI.SIM")]
    [TestCase("Simulator:Bank:StandingAccounts:3:AccountNumber", "SIM-OTHER-FUND-USD", "SIM-DEMO-FUND-USD")]
    [TestCase("Simulator:Bank:StandingAccounts:4:AccountNumber", "SIM-OTHER-FUND-NZD", "SIM-DEMO-FUND-NZD")]
    [TestCase("Simulator:Custodian:StandingAccounts:2:AccountNumber", "SIM-OTHER-FUND-CUSTODY-USD", "SIM-DEMO-FUND-CUSTODY-USD")]
    [TestCase("Simulator:Custodian:StandingAccounts:3:AccountNumber", "SIM-OTHER-FUND-CUSTODY-NZD", "SIM-DEMO-FUND-CUSTODY-NZD")]
    public async Task AMissingStandingAccountOrInstrument_Fails_NamingIt_AndWritesNothing(string key, string value, string missing)
    {
        var settings = new Dictionary<string, string?>(Standing) { [key] = value };
        foreach (var income in Standing.Where(pair => pair.Key.EndsWith(":IncomeAccountNumber", StringComparison.Ordinal) && pair.Value == missing))
        {
            settings[income.Key] = value;
        }

        using var host = await HostAsync($"rich_seed_missing_{missing.Replace('.', '_').Replace('-', '_').ToLowerInvariant()}", settings);
        var before = await CountsAsync(host);
        var logs = new CapturedLogs(host.Services);

        (await SimulatorRichSeed.RunAsync(logs.Services, isDevelopment: false, CancellationToken.None))
            .ShouldBe(SimulatorRichSeedResult.Failed);

        logs.Lines.ShouldContain(line => line.StartsWith("Rich seed: ") && line.Contains(missing));
        (await CountsAsync(host)).ShouldBe(before);
    }

    private static async Task<SimulatorFactory> HostAsync(string suffix, IReadOnlyDictionary<string, string?>? settings = null)
    {
        var host = new SimulatorFactory(await SimulatorTestSetup.CreateScratchDatabaseAsync(suffix), settings: settings ?? Standing);
        _ = host.Server;
        return host;
    }

    private static Task<List<BankLine>> LinesOfAsync(SimulatorDbContext db, string accountNumber) =>
        db.BankLines.AsNoTracking()
            .Where(line => db.BankAccounts.Any(account => account.Id == line.BankAccountId && account.AccountNumber == accountNumber))
            .ToListAsync();

    private static async Task<(int Lines, int Movements, int Actions, int Log)> CountsAsync(SimulatorFactory host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SimulatorDbContext>();
        return (await db.BankLines.CountAsync(), await db.CustodianMovements.CountAsync(),
            await db.MarketCorporateActions.CountAsync(), await db.ControlLog.CountAsync());
    }
}

/// <summary>The lines a run logs: the host's services with a logger factory that also writes to <see cref="Lines"/>.</summary>
internal sealed class CapturedLogs : ILoggerProvider
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _lines = new();

    public CapturedLogs(IServiceProvider inner)
    {
        Services = new LoggedServices(inner, LoggerFactory.Create(builder => builder.AddProvider(this)));
    }

    public IServiceProvider Services { get; }

    public IReadOnlyList<string> Lines => [.. _lines];

    public ILogger CreateLogger(string categoryName) => new Logger(_lines);

    public void Dispose()
    {
    }

    private sealed class LoggedServices(IServiceProvider inner, ILoggerFactory loggers) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType == typeof(ILoggerFactory) ? loggers : inner.GetService(serviceType);
    }

    private sealed class Logger(System.Collections.Concurrent.ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Enqueue(formatter(state, exception));
    }
}
