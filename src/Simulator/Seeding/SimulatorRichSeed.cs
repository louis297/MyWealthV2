using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Bank;
using MyWealthV2.Simulator.Broker;
using MyWealthV2.Simulator.Custodian;
using MyWealthV2.Simulator.Data;
using MyWealthV2.Simulator.Market;
using MyWealthV2.Simulator.Screening;
using MyWealthV2.Simulator.Worlds;

namespace MyWealthV2.Simulator.Seeding;

/// <summary>What one run of the simulator side of the rich seed did (rich-demo-seed R1, R28).</summary>
public enum SimulatorRichSeedResult
{
    Failed = 0,
    Seeded = 1,
    AlreadySeeded = 2
}

/// <summary>
/// Rich-demo-seed R27–R29: the outside parties' side of the rich seed, <c>simulator --seed-rich</c>. It writes through
/// the control routes' own handlers, as the actor <see cref="Actor"/>, on the demo firm's standing accounts only: the
/// simulator's own account numbers, so it reads no platform data. References match nothing on the platform, so the
/// receipts and movements stay unmatched there.
/// </summary>
public static class SimulatorRichSeed
{
    public const string Argument = "--seed-rich";

    /// <summary>R28: the control log action that marks a world as seeded.</summary>
    public const string LogAction = "RichSeed";

    public const string Actor = "Rich seed";

    private static readonly string[] TrustAccounts = ["SIM-DEMO-USD", "SIM-DEMO-NZD"];
    private static readonly (string Number, string Symbol)[] SafekeepingAccounts =
        [("SIM-DEMO-CUSTODY-USD", "AAPL"), ("SIM-DEMO-CUSTODY-NZD", "FPH")];
    private static readonly string[] Instruments = ["ACME.SIM", "KIWI.SIM"];

    /// <summary>The accounts of the managed fund of rich-demo-seed R43: they must be there, and nothing is written on them
    /// (R27).</summary>
    private static readonly string[] FundBankAccounts = ["SIM-DEMO-FUND-USD", "SIM-DEMO-FUND-NZD"];
    private static readonly string[] FundSafekeepingAccounts = ["SIM-DEMO-FUND-CUSTODY-USD", "SIM-DEMO-FUND-CUSTODY-NZD"];

    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], Argument, StringComparison.Ordinal);

    public static int ExitCode(SimulatorRichSeedResult result) =>
        result is SimulatorRichSeedResult.Seeded or SimulatorRichSeedResult.AlreadySeeded ? 0 : 1;

    /// <summary>
    /// Rich-seed-outside-development R1: the argument is the only switch, so <paramref name="isDevelopment"/> does not
    /// change what a run does; the host passes it as the platform side's host does.
    /// </summary>
    public static async Task<SimulatorRichSeedResult> RunAsync(IServiceProvider services, bool isDevelopment, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SimulatorRichSeed).FullName!);
        try
        {
            var world = await WorldAsync(services, cancellationToken);
            if (await IsSeededAsync(services, world.WorldId, cancellationToken))
            {
                logger.LogInformation("Rich seed: already seeded");
                return SimulatorRichSeedResult.AlreadySeeded;
            }

            // Rich-seed-outside-development R19: the standing accounts and instruments it names, before its first write.
            var missing = await MissingAsync(services, cancellationToken);
            if (missing.Count > 0)
            {
                foreach (var item in missing)
                {
                    logger.LogError("Rich seed: {Missing} is not in the simulator. Nothing was written.", item);
                }

                return SimulatorRichSeedResult.Failed;
            }

            var today = DateOnly.FromDateTime(world.Now(services.GetRequiredService<TimeProvider>().GetUtcNow()).UtcDateTime);
            await BankAsync(services, today, cancellationToken);
            await CustodianAsync(services, cancellationToken);
            await MarketAsync(services, today, cancellationToken);
            await ScreeningAsync(services, cancellationToken);
            await IdentityChecksAsync(services, cancellationToken);
            await LogRunAsync(services, world.WorldId, cancellationToken);
            logger.LogInformation("Rich seed: simulator done for world {WorldId}", world.WorldId);
            return SimulatorRichSeedResult.Seeded;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Rich seed failed. Part of its data may be written; reset the world before running it again.");
            return SimulatorRichSeedResult.Failed;
        }
    }

    /// <summary>R27: on each demo trust account four receipts with references that match nothing, one delivered twice
    /// and one recalled, a charge and the bank's interest, with value dates in the last 30 days.</summary>
    private static async Task BankAsync(IServiceProvider services, DateOnly today, CancellationToken cancellationToken)
    {
        (string Payer, string? Reference, decimal Amount, int DaysBack)[] receipts =
        [
            ("J & M SMITH", "INV 2291", 1_250.00m, 3),
            ("A PATEL", null, 640.50m, 8),
            ("HOLLOWAY TRUST", "SAVINGS DEC", 15_000.00m, 15),
            ("K NGATA", "RENT REFUND", 212.75m, 26)
        ];
        foreach (var (number, index) in TrustAccounts.Select((number, index) => (number, index)))
        {
            foreach (var (payer, reference, amount, daysBack) in receipts)
            {
                await SendAsync(services, (http, db, time) => BankControlEndpoints.AddReceiptAsync(
                    new AddReceiptRequest(number, amount, reference, payer, $"12-3456-{7_000_000 + daysBack}-00",
                        today.AddDays(-daysBack), "PT0S", DeliverTwice: index == 0 && daysBack == 8),
                    http, db, time), cancellationToken);
            }

            var recalled = await SendAsync(services, (http, db, time) => BankControlEndpoints.AddReceiptAsync(
                new AddReceiptRequest(number, 499.00m, "WRONG ACCOUNT", "B WILLIAMS", "12-3456-7999999-00",
                    today.AddDays(-5), "PT0S", DeliverTwice: false),
                http, db, time), cancellationToken);
            var receiptId = ((AddedReceipt)recalled!).Id;
            await SendAsync(services, (http, db, time) => BankControlEndpoints.RecallAsync(
                receiptId, new RecallRequest("Paid into the wrong account by the payer's bank", "PT0S"), http, db, time), cancellationToken);
            await SendAsync(services, (http, db, time) => BankControlEndpoints.AddChargeAsync(
                new AddChargeRequest(number, 15.00m, "MONTHLY ACCOUNT FEE", today.AddDays(-1), "PT0S", OmitFromFeed: false),
                http, db, time), cancellationToken);
            await SendAsync(services, (http, db, time) => BankControlEndpoints.AddInterestAsync(
                new AddInterestRequest(number, 42.17m, "CREDIT INTEREST", today.AddDays(-1), "PT0S", OmitFromFeed: false),
                http, db, time), cancellationToken);
        }
    }

    /// <summary>
    /// Due-diligence-screening §9.1: three invented entries on invented lists. The first has the legal name of a rich-seed
    /// Customer, Siobhán O'Connor of the seed's edge names (rich-demo-seed R11), with another date of birth, so that the
    /// provider's first answer for that Customer carries a hit to dismiss. Every person is invented (R55).
    /// </summary>
    private static async Task ScreeningAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        AddScreeningEntryRequest[] entries =
        [
            new("PoliticallyExposedPerson", "O'Connor", "Siobhán", "1948-03-03", null, "Sample list of prominent public functions",
                "Sample entry: an invented former mayor of an invented city."),
            new("Sanctions", "Halvorsen-Pike", "Dorian", "1962-07-19", "NZ", "Sample consolidated sanctions list",
                "Sample entry: an invented designation of an invented person."),
            new("PoliticallyExposedPerson", "Fairweather-Lusk", "Imogen", null, null, "Sample list of prominent public functions",
                "Sample entry: an invented close associate of an invented minister.")
        ];
        foreach (var entry in entries)
        {
            await SendAsync(services, (http, db, time) => ScreeningControlEndpoints.AddEntryAsync(entry, http, db, time), cancellationToken);
        }
    }

    /// <summary>
    /// Due-diligence-identity-checks §9.1: identity records of three rich-seed Customers of the seed's edge names
    /// (rich-demo-seed R11) in two sample sources, with the dates of birth the platform's rich seed gives them at its
    /// default seed; Siobhán O'Connor's record has another date of birth, so that a check asked for by hand on a seeded
    /// host reads a date that did not match. Every person and number is invented (R44).
    /// </summary>
    private static async Task IdentityChecksAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        MyWealthV2.Simulator.IdentityChecks.AddIdentityRecordRequest[] records =
        [
            new("Sample passport register", "Ngāwhika", "Tāne", "1968-02-10", "Passport", "NZ", "SP680210", null),
            new("Sample credit file", "Ngāwhika", "Tāne", "1968-02-10", null, null, null, "Sample entry: an invented credit file."),
            new("Sample credit file", "O'Connor", "Siobhán", "1953-05-02", null, null, null, "Sample entry: an invented credit file."),
            new("Sample credit file", "Lee-Whitaker", "Hannah", "1994-11-18", null, null, null, "Sample entry: an invented credit file.")
        ];
        foreach (var record in records)
        {
            await SendAsync(services, (http, db, time) =>
                MyWealthV2.Simulator.IdentityChecks.IdentityCheckControlEndpoints.AddRecordAsync(record, http, db, time), cancellationToken);
        }
    }

    /// <summary>R27: on each demo safekeeping account two movements in from a counterparty no transfer names.</summary>
    private static async Task CustodianAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        foreach (var (number, symbol) in SafekeepingAccounts)
        {
            foreach (var (quantity, reference) in new[] { (12m, "XFER 88213"), (30m, "CHESS 55120") })
            {
                await SendAsync(services, (http, db, time) => CustodianControlEndpoints.AddMovementAsync(
                    new AddCustodianMovementRequest(number, "In", symbol, quantity, "Unknown Nominees Limited", "UNK-7781", reference, false),
                    http, db, time, http.RequestServices.GetRequiredService<BrokerBankAccounts>()), cancellationToken);
            }
        }
    }

    /// <summary>R27: two corporate actions announced on the simulated instruments, the first one effective from the next
    /// simulator day, and one cancelled. An ex-date must be after the simulator day, so none is effective at once.</summary>
    private static async Task MarketAsync(IServiceProvider services, DateOnly today, CancellationToken cancellationToken)
    {
        await SendAsync(services, (http, db, time) => MarketCorporateActionEndpoints.AnnounceAsync(
            new AnnounceCorporateActionRequest(Instruments[0], nameof(MarketCorporateActionKind.Split), 2, 1, today.AddDays(1), today.AddDays(2), null),
            http, db, time), cancellationToken);
        await SendAsync(services, (http, db, time) => MarketCorporateActionEndpoints.AnnounceAsync(
            new AnnounceCorporateActionRequest(Instruments[1], nameof(MarketCorporateActionKind.Bonus), 1, 10, today.AddDays(20), today.AddDays(21), null),
            http, db, time), cancellationToken);
        var announced = await SendAsync(services, (http, db, time) => MarketCorporateActionEndpoints.AnnounceAsync(
            new AnnounceCorporateActionRequest(Instruments[0], nameof(MarketCorporateActionKind.Consolidation), 1, 2, today.AddDays(40), today.AddDays(41), null),
            http, db, time), cancellationToken);
        var id = ((AnnouncedCorporateAction)announced!).Id;
        await SendAsync(services, (http, db, time) => MarketCorporateActionEndpoints.CancelAsync(id, http, db, time), cancellationToken);
    }

    /// <summary>Runs one control handler in its own scope, as <see cref="Actor"/>; anything but a success throws.</summary>
    private static async Task<object?> SendAsync(
        IServiceProvider services, Func<HttpContext, SimulatorDbContext, TimeProvider, Task<IResult>> handler, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var http = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("email", Actor)], "RichSeed")),
            RequestAborted = cancellationToken
        };
        var result = await handler(http, scope.ServiceProvider.GetRequiredService<SimulatorDbContext>(), scope.ServiceProvider.GetRequiredService<TimeProvider>());
        var status = (result as IStatusCodeHttpResult)?.StatusCode ?? StatusCodes.Status200OK;
        var value = (result as IValueHttpResult)?.Value;
        if (status >= 300)
        {
            throw new InvalidOperationException($"A control write was refused ({status}): {JsonSerializer.Serialize(value)}");
        }

        return value;
    }

    private static async Task<World> WorldAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SimulatorDbContext>().Worlds.AsNoTracking().SingleAsync(cancellationToken);
    }

    /// <summary>
    /// Rich-seed-outside-development R19: the bank accounts, safekeeping accounts and instruments the seed names, on either
    /// side, that the simulator does not have. Their numbers are not read from the simulator's settings.
    /// </summary>
    private static async Task<List<string>> MissingAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SimulatorDbContext>();
        var bankAccounts = TrustAccounts.Concat(FundBankAccounts).ToList();
        var safekeeping = SafekeepingAccounts.Select(account => account.Number).Concat(FundSafekeepingAccounts).ToList();
        var bank = await db.BankAccounts.AsNoTracking()
            .Where(account => bankAccounts.Contains(account.AccountNumber)).Select(account => account.AccountNumber).ToListAsync(cancellationToken);
        var custody = await db.CustodianAccounts.AsNoTracking()
            .Where(account => safekeeping.Contains(account.AccountNumber)).Select(account => account.AccountNumber).ToListAsync(cancellationToken);
        var instruments = await db.MarketInstruments.AsNoTracking()
            .Where(instrument => Instruments.Contains(instrument.Symbol)).Select(instrument => instrument.Symbol).ToListAsync(cancellationToken);
        return
        [
            .. bankAccounts.Except(bank).Select(number => $"bank account {number}"),
            .. safekeeping.Except(custody).Select(number => $"safekeeping account {number}"),
            .. Instruments.Except(instruments).Select(symbol => $"instrument {symbol}")
        ];
    }

    /// <summary>R28: the control log is kept across resets, so the marker names the world it seeded.</summary>
    private static async Task<bool> IsSeededAsync(IServiceProvider services, Guid worldId, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var detail = Detail(worldId);
        return await scope.ServiceProvider.GetRequiredService<SimulatorDbContext>().ControlLog.AsNoTracking()
            .AnyAsync(entry => entry.Action == LogAction && entry.Detail == detail, cancellationToken);
    }

    private static async Task LogRunAsync(IServiceProvider services, Guid worldId, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SimulatorDbContext>();
        var world = await db.Worlds.AsNoTracking().SingleAsync(cancellationToken);
        var realNow = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        db.ControlLog.Add(ControlLogEntry.Create(realNow, world.Now(realNow), Actor, LogAction, Detail(worldId)));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Detail(Guid worldId) => JsonSerializer.Serialize(new { worldId });
}
