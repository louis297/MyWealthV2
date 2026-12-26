using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Accounts.Commands.CreateAccount;
using MyWealthV2.Application.LedgerChecks;
using MyWealthV2.Domain.Common;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R19–R21, R23. A Custodial account is opened with <c>CreateAccount</c> by the Customer's Adviser, so it
/// gets its deposit reference as any new one does; its opening day is then moved back into the window, and its past is
/// written as rows, as TestSeed writes its Custodial demo account, because no flow books before the day an Account was
/// created (outside-date-booking). The ledger check of the tenant must agree afterwards.
/// </summary>
public static class RichSeedCustodial
{
    /// <summary>R19: about twelve at scale 1.</summary>
    public const int BaseAccounts = 12;

    /// <summary>R19, R25: at least three at any scale: one for the requests, and two for the rebalances, since an
    /// account with an open transfer of securities cannot be given a portfolio and holds one open rebalance at a time.</summary>
    public static int AccountCount(RichSeedSettings settings) => Math.Max(3, settings.Count(BaseAccounts));

    private const string CreatedBy = "system";

    private static readonly string[] UsdSymbols = ["VTI", "AAPL", "MSFT"];
    private static readonly string[] NzdSymbols = ["AIA", "FPH", "MEL"];

    /// <summary>A Custodial account the seed opened, for the requests made on it later (R24).</summary>
    public sealed record OpenedAccount(Guid Id, string CustomerEmail, string AdviserEmail, string Currency);

    public static async Task<IReadOnlyList<OpenedAccount>> RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        SeedWindow window,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var active = people.Customers.Where(customer => !customer.Disabled).ToList();
        var opened = new List<OpenedAccount>();
        for (var index = 0; index < AccountCount(settings); index++)
        {
            var customer = active[index % active.Count];
            var currency = index % 2 == 0 ? "USD" : "NZD";
            var round = index / active.Count;
            var id = await actor.SendAsync(directory[customer.AdviserEmail], new CreateAccountCommand
            {
                CustomerId = directory[customer.Email],
                Name = (currency == "USD" ? "Managed US portfolio" : "Managed NZ portfolio") + (round > 0 ? $" {round + 1}" : ""),
                Type = nameof(AccountType.Brokerage),
                CustodyMode = nameof(CustodyMode.Custodial),
                Currency = currency
            }, cancellationToken);

            var random = RichSeedRandom.For(settings.Seed, "custodial-account", index);
            await WriteHistoryAsync(services, id, window, random, cancellationToken);
            opened.Add(new OpenedAccount(id, customer.Email, customer.AdviserEmail, currency));
        }

        await EnsureInterestSchedulesAsync(services, window, cancellationToken);
        await EnsureLedgerAgreesAsync(services, directory, cancellationToken);
        return opened;
    }

    private static async Task WriteHistoryAsync(
        IServiceProvider services, Guid accountId, SeedWindow window, Random random, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.SingleAsync(row => row.PublicId == accountId, cancellationToken);
        var symbols = account.Currency == "USD" ? UsdSymbols : NzdSymbols;
        var instruments = await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.TenantId == account.TenantId && symbols.Contains(instrument.Symbol))
            .ToListAsync(cancellationToken);

        // R19: opened in the first half of the window, on the UTC day of its funding.
        var opened = new DateTimeOffset(window.DayAt(random.Next(150)).ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero);
        account.Created = opened;

        var cash = 0m;
        var held = new Dictionary<int, (decimal Quantity, decimal Cost)>();
        var scale = account.Currency == "USD" ? 1m : 1.6m;

        void Add(Transaction transaction)
        {
            Stamp(transaction);
            foreach (var leg in transaction.CashLegs)
            {
                Stamp(leg);
                cash += leg.Amount;
            }

            foreach (var leg in transaction.SecurityLegs)
            {
                Stamp(leg);
                var before = held.GetValueOrDefault(leg.InstrumentId);
                held[leg.InstrumentId] = (before.Quantity + leg.Quantity, before.Cost + leg.CostAmount);
            }

            db.Transactions.Add(transaction);
        }

        Add(Transaction.Post(
            account.TenantId, account.Id, TransactionType.TransferIn,
            decimal.Round((50_000m + 200_000m * (decimal)random.NextDouble()) * scale, 2),
            account.Currency, opened, "Initial funding", null, TransactionSource.Seed, cash, 0));

        var month = 0;
        for (var start = DateOnly.FromDateTime(opened.UtcDateTime); ; start = start.AddMonths(1), month++)
        {
            var buyDay = Weekday(start.AddDays(7));
            if (buyDay > window.To)
            {
                break;
            }

            if (month % 3 == 2)
            {
                Add(Transaction.Post(
                    account.TenantId, account.Id, TransactionType.TransferIn,
                    decimal.Round((5_000m + 15_000m * (decimal)random.NextDouble()) * scale, 2),
                    account.Currency, At(start.AddDays(2)), "Top-up", null, TransactionSource.Seed, cash, 0));
            }

            var instrument = instruments[random.Next(instruments.Count)];
            var price = await PriceAsync(db, instrument.Id, buyDay, cancellationToken);
            var quantity = decimal.Floor(cash * 0.2m / price);
            if (quantity >= 1m)
            {
                Add(Transaction.PostBuy(
                    account.TenantId, account.Id, account.Type, account.Currency, instrument.Id, quantity,
                    Money.Create(price, instrument.QuoteCurrency.Trim()), 1m, At(buyDay), "Monthly purchase", null,
                    TransactionSource.Seed, cash));
            }

            var sellDay = Weekday(start.AddDays(18));
            if (month % 4 == 3 && sellDay <= window.To)
            {
                var largest = held.Where(pair => pair.Value.Quantity >= 3m).OrderByDescending(pair => pair.Value.Quantity).FirstOrDefault();
                if (largest.Value.Quantity >= 3m)
                {
                    var sold = instruments.Single(row => row.Id == largest.Key);
                    var sellPrice = await PriceAsync(db, sold.Id, sellDay, cancellationToken);
                    Add(Transaction.PostSell(
                        account.TenantId, account.Id, account.Type, account.Currency, sold.Id,
                        decimal.Floor(largest.Value.Quantity / 3m), Money.Create(sellPrice, sold.QuoteCurrency.Trim()), 1m,
                        At(sellDay), "Rebalancing sale", null, TransactionSource.Seed, cash,
                        largest.Value.Quantity, largest.Value.Cost));
                }
            }
        }

        foreach (var (instrumentId, totals) in held.Where(pair => pair.Value.Quantity != 0m))
        {
            var currency = instruments.Single(row => row.Id == instrumentId).QuoteCurrency.Trim();
            var holding = Holding.Create(account.TenantId, account.Id, instrumentId, totals.Quantity, totals.Cost, currency);
            Stamp(holding);
            db.Holdings.Add(holding);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>R21: one schedule per client money currency from the first day of the window, written as a row because
    /// the command refuses a past first day, as TestSeed writes its advisory fee schedules.</summary>
    private static async Task EnsureInterestSchedulesAsync(IServiceProvider services, SeedWindow window, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode, cancellationToken);
        foreach (var (code, name, bands) in new (string, string, FeeBand[])[]
                 {
                     ("USD", "United States Dollar", [new FeeBand(0m, 2.5m), new FeeBand(100000m, 1.75m)]),
                     ("NZD", "New Zealand Dollar", [new FeeBand(0m, 3m)])
                 })
        {
            if (await db.InterestRateSchedules.AnyAsync(
                    row => row.TenantId == tenant.Id && row.Currency == code && row.EffectiveFrom == window.From, cancellationToken))
            {
                continue;
            }

            var schedule = InterestRateSchedule.Create(tenant.Id, Currency.Create(code, name, 2), window.From, bands, window.From.AddDays(-1));
            Stamp(schedule);
            db.InterestRateSchedules.Add(schedule);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>R23: the rows written above must leave a ledger that agrees.</summary>
    internal static async Task EnsureLedgerAgreesAsync(
        IServiceProvider services, RichSeedPeopleDirectory directory, CancellationToken cancellationToken)
    {
        Guid tenant;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            tenant = await db.Tenants.AsNoTracking()
                .Where(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                .Select(row => row.PublicId)
                .SingleAsync(cancellationToken);
        }

        var check = await services.GetRequiredService<IRichSeedActor>().SendAsync(
            directory[DevelopmentIdentitySeeder.TenantAdminEmail], new GetLedgerCheckQuery(tenant, null), cancellationToken);
        if (!check.Agrees)
        {
            throw new InvalidOperationException(
                $"The ledger check of tenant demo lists {check.Holdings.Count} holdings and {check.Accounts.Count} accounts.");
        }
    }

    internal static async Task<decimal> PriceAsync(ApplicationDbContext db, int instrumentId, DateOnly day, CancellationToken cancellationToken) =>
        await db.InstrumentPrices.AsNoTracking()
            .Where(row => row.InstrumentId == instrumentId && row.AsOfDate <= day)
            .OrderByDescending(row => row.AsOfDate)
            .Select(row => row.Price)
            .FirstAsync(cancellationToken);

    internal static DateTimeOffset At(DateOnly day) => new(day.ToDateTime(new TimeOnly(11, 0)), TimeSpan.Zero);

    internal static DateOnly Weekday(DateOnly day) => day.DayOfWeek switch
    {
        DayOfWeek.Saturday => day.AddDays(2),
        DayOfWeek.Sunday => day.AddDays(1),
        _ => day
    };

    internal static void Stamp(BaseAuditableEntity entity)
    {
        entity.Created = entity.Created == default ? TimeProvider.System.GetUtcNow() : entity.Created;
        entity.CreatedBy = CreatedBy;
    }
}
