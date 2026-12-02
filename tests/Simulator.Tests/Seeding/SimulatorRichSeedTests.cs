using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Simulator.Bank;
using MyWealthV2.Simulator.Data;
using MyWealthV2.Simulator.Market;
using MyWealthV2.Simulator.Seeding;
using MyWealthV2.Simulator.Tests.Control;

namespace MyWealthV2.Simulator.Tests.Seeding;

/// <summary>Rich-demo-seed R1, R2, R27–R29: the outside parties' side of the rich seed.</summary>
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
        ["Simulator:Custodian:StandingAccounts:0:AccountNumber"] = "SIM-DEMO-CUSTODY-USD",
        ["Simulator:Custodian:StandingAccounts:0:Currency"] = "USD",
        ["Simulator:Custodian:StandingAccounts:0:Name"] = "Demo Advisory Nominees",
        ["Simulator:Custodian:StandingAccounts:0:IncomeAccountNumber"] = "SIM-DEMO-USD",
        ["Simulator:Custodian:StandingAccounts:1:AccountNumber"] = "SIM-DEMO-CUSTODY-NZD",
        ["Simulator:Custodian:StandingAccounts:1:Currency"] = "NZD",
        ["Simulator:Custodian:StandingAccounts:1:Name"] = "Demo Advisory Nominees",
        ["Simulator:Custodian:StandingAccounts:1:IncomeAccountNumber"] = "SIM-DEMO-NZD",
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

        foreach (var number in new[] { "SIM-DEMO-CUSTODY-USD", "SIM-DEMO-CUSTODY-NZD" })
        {
            (await db.CustodianMovements.AsNoTracking()
                    .CountAsync(movement => movement.AccountNumber == number))
                .ShouldBeGreaterThanOrEqualTo(2, $"movements on {number}");
        }

        var actions = await db.MarketCorporateActions.AsNoTracking().Select(action => action.Status).ToListAsync();
        actions.Count(status => status == MarketCorporateActionStatus.Announced).ShouldBe(2);
        actions.Count(status => status == MarketCorporateActionStatus.Cancelled).ShouldBe(1);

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

    [Test]
    public async Task OutsideDevelopment_WritesNothing()
    {
        using var host = await HostAsync("rich_seed_production");
        var before = await CountsAsync(host);

        (await SimulatorRichSeed.RunAsync(host.Services, isDevelopment: false, CancellationToken.None))
            .ShouldBe(SimulatorRichSeedResult.NotDevelopment);

        (await CountsAsync(host)).ShouldBe(before);
    }

    private static async Task<SimulatorFactory> HostAsync(string suffix)
    {
        var host = new SimulatorFactory(await SimulatorTestSetup.CreateScratchDatabaseAsync(suffix), settings: Standing);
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
