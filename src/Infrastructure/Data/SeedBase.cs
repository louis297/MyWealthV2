using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Application.Instruments;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.MarketData;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data;

/// <summary>One person of the seed base. A Customer names the Adviser they belong to.</summary>
public sealed record SeedBasePerson(UserRole Role, string Name, string Email, string? AdviserEmail = null);

/// <summary>One simulated instrument of the seed base, with its tax attributes, its asset category and the price TestSeed writes for it.</summary>
public sealed record SeedBaseInstrument(
    string Symbol, string Name, string QuoteCurrency, string IssuerCountry, FifTreatment Treatment,
    AssetCategory Category, decimal OpeningPrice);

/// <summary>
/// Rich-seed-outside-development R6–R9: the seed base, what the rich seed stands on in tenant <c>demo</c>. Its people
/// and firm settings have this one definition: the rich seed ensures them in any environment, and on a Development start
/// <see cref="DevelopmentIdentitySeeder"/> and <see cref="TestSeed"/> write them from it with the Development password.
/// Every row is written only where it is missing; an existing row is never changed. It writes no Account, Transaction,
/// Holding, portfolio, price or rate (R9).
/// </summary>
public static class SeedBase
{
    public const string CreatedBy = "system";

    /// <summary>The bank connection the seeded client money accounts are read through (deposit-matching §9.1).</summary>
    public const string SimulatorBankConnection = "simulator";

    /// <summary>In-kind transfers §9.1: the custodian connection of the seeded safekeeping accounts.</summary>
    public const string SimulatorCustodianConnection = "simulator";

    /// <summary>Simulated instruments §9.1: the market data connection that prices the simulated instruments.</summary>
    public const string SimulatorMarketDataConnection = "simulator";

    /// <summary>R6: the five people of tenant <c>demo</c>, in the order they are written; the fifth is the ComplianceOfficer
    /// of compliance-role R28.</summary>
    public static IReadOnlyList<SeedBasePerson> People { get; } =
    [
        new(UserRole.TenantAdmin, "Tenant Admin", DevelopmentIdentitySeeder.TenantAdminEmail),
        new(UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail),
        new(UserRole.TenantAdmin, "Tenant Admin B", DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail),
        new(UserRole.Customer, TestSeed.DemoCustomerName, TestSeed.DemoCustomerEmail, DevelopmentIdentitySeeder.AdviserEmail),
        new(UserRole.ComplianceOfficer, "Compliance Officer", DevelopmentIdentitySeeder.DemoComplianceOfficerEmail)
    ];

    /// <summary>
    /// Simulated instruments §9.1, instrument-tax-attributes R25: the simulator's standing instruments, classified so a
    /// Custodial account holds a classified Instrument of each kind.
    /// </summary>
    public static IReadOnlyList<SeedBaseInstrument> SimulatedInstruments { get; } =
    [
        new("ACME.SIM", "Acme Simulated Holdings", "USD", "US", FifTreatment.Attributing, AssetCategory.InternationalEquities, 100m),
        new("KIWI.SIM", "Kiwi Simulated Fund", "NZD", "NZ", FifTreatment.NotForeign, AssetCategory.AustralasianEquities, 5m)
    ];

    /// <summary>
    /// R6: the four people of tenant <c>demo</c>, each Active with a confirmed email and <paramref name="password"/>,
    /// written with its identity row in one transaction. A person is missing when tenant <c>demo</c> has no person of
    /// that role and email. <paramref name="services"/> is a scope's provider.
    /// </summary>
    public static async Task EnsurePeopleAsync(IServiceProvider services, string password, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var tenant = await DemoTenantAsync(db, cancellationToken);
        foreach (var person in People)
        {
            int? adviserId = null;
            if (person.AdviserEmail is { } adviserEmail)
            {
                adviserId = await db.DomainUsers.AsNoTracking()
                    .Where(row => row.TenantId == tenant.Id && row.Role == UserRole.Adviser && row.Email == adviserEmail)
                    .Select(row => (int?)row.Id)
                    .SingleOrDefaultAsync(cancellationToken)
                    ?? throw new InvalidOperationException($"Seed base: Adviser {adviserEmail} is missing in tenant {tenant.Code}.");
            }

            await DevelopmentIdentitySeeder.EnsurePersonAsync(
                db, userManager, person.Role, person.Name, person.Email, password, tenant.Id, cancellationToken, adviserId);
        }
    }

    /// <summary>
    /// R7: the firm settings of tenant <c>demo</c>, as TestSeed writes them: the client money and safekeeping accounts in
    /// USD and NZD, the advisory fee schedules, the USD trade fee schedule, and the simulated instruments when the host
    /// has the market data connection <c>simulator</c>. <paramref name="services"/> is a scope's provider.
    /// </summary>
    public static async Task EnsureFirmSettingsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var tenant = await DemoTenantAsync(db, cancellationToken);
        await EnsureClientMoneyAccountsAsync(db, tenant, cancellationToken);
        await EnsureSafekeepingAccountsAsync(db, tenant, cancellationToken);
        await EnsureAdvisoryFeeSchedulesAsync(db, tenant.Id, cancellationToken);
        await EnsureTradeFeeScheduleAsync(db, tenant.Id, cancellationToken);
        if (services.GetService<MarketDataConnections>()?.Named(SimulatorMarketDataConnection) is not null)
        {
            var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            await EnsureSimulatedInstrumentsAsync(db, tenant.Id, InstrumentTaxYears.Latest(time), cancellationToken);
        }
    }

    /// <summary>The simulated instruments with their tax attributes and asset categories, where missing. TestSeed also writes their prices.</summary>
    internal static async Task<IReadOnlyList<Instrument>> EnsureSimulatedInstrumentsAsync(
        ApplicationDbContext db, int tenantId, int latestTaxYear, CancellationToken cancellationToken)
    {
        var instruments = new List<Instrument>();
        foreach (var item in SimulatedInstruments)
        {
            var instrument = await db.Instruments.Include(row => row.FifTreatments).Include(row => row.AssetCategories)
                .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.Symbol == item.Symbol, cancellationToken);
            if (instrument is null)
            {
                instrument = Instrument.Create(tenantId, item.Symbol, item.Name, Currency.Create(item.QuoteCurrency, item.QuoteCurrency, 2));
                instrument.Created = TimeProvider.System.GetUtcNow();
                instrument.CreatedBy = CreatedBy;
                db.Instruments.Add(instrument);
                await db.SaveChangesAsync(cancellationToken);
            }

            var classified = DemoCatalog.Classify(instrument, item.IssuerCountry, item.Treatment, null, null, latestTaxYear, CreatedBy)
                             != DemoClassification.AlreadyClassified;
            if (DemoCatalog.Categorise(instrument, item.Category, CreatedBy) || classified)
            {
                await db.SaveChangesAsync(cancellationToken);
            }

            instruments.Add(instrument);
        }

        return instruments;
    }

    private static async Task<Tenant> DemoTenantAsync(ApplicationDbContext db, CancellationToken cancellationToken) =>
        await db.Tenants.SingleOrDefaultAsync(row => row.Code == DemoCatalog.TenantCode, cancellationToken)
        ?? throw new InvalidOperationException($"Seed base: tenant {DemoCatalog.TenantCode} does not exist.");

    /// <summary>R7: the currencies of the client money and safekeeping accounts.</summary>
    public static IReadOnlyList<string> ClientMoneyCurrencies { get; } = ["USD", "NZD"];

    /// <summary>
    /// An active client money account in USD and in NZD (client-money-accounts §9.1), so the Custodial demo
    /// account has deposit instructions and new Custodial accounts open in those currencies. Idempotent on
    /// (tenant, currency, active).
    /// </summary>
    internal static async Task EnsureClientMoneyAccountsAsync(
        ApplicationDbContext db,
        Tenant tenant,
        CancellationToken cancellationToken)
    {
        foreach (var code in ClientMoneyCurrencies)
        {
            var exists = await db.ClientMoneyAccounts.AnyAsync(
                row => row.TenantId == tenant.Id && row.ManagedFundId == null && row.Currency == code && row.IsActive, cancellationToken);
            if (exists)
            {
                continue;
            }

            var currency = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == code, cancellationToken);
            var row = ClientMoneyAccount.Create(
                tenant.Id,
                currency,
                "Simulator Bank",
                $"{tenant.Name} Client Funds Trust Account",
                $"SIM-{tenant.Code.ToUpperInvariant()}-{code}",
                SimulatorBankConnection);
            row.Created = TimeProvider.System.GetUtcNow();
            row.CreatedBy = CreatedBy;
            db.ClientMoneyAccounts.Add(row);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// In-kind transfers §9.1: for each client money currency an active safekeeping account on connection
    /// <c>simulator</c>, the standing custodian accounts the AppHost opens in the simulator. Idempotent on
    /// (tenant, currency, active).
    /// </summary>
    internal static async Task EnsureSafekeepingAccountsAsync(
        ApplicationDbContext db,
        Tenant tenant,
        CancellationToken cancellationToken)
    {
        foreach (var code in ClientMoneyCurrencies)
        {
            var exists = await db.SafekeepingAccounts.AnyAsync(
                row => row.TenantId == tenant.Id && row.ManagedFundId == null && row.Currency == code && row.IsActive, cancellationToken);
            if (exists)
            {
                continue;
            }

            var currency = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == code, cancellationToken);
            var row = SafekeepingAccount.Create(
                tenant.Id,
                currency,
                "Simulator Custody",
                $"{tenant.Name} Nominees",
                $"SIM-{tenant.Code.ToUpperInvariant()}-CUSTODY-{code}",
                SimulatorCustodianConnection);
            row.Created = TimeProvider.System.GetUtcNow();
            row.CreatedBy = CreatedBy;
            db.SafekeepingAccounts.Add(row);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// One USD trade fee schedule (the demo brokerage and VTI are USD): 0.5% to 10,000 then 0.3%, minimum 10. It
    /// starts the day after the cut-off date at seed time, so it obeys trade-fees R10 and no seeded trade has a fee.
    /// </summary>
    internal static async Task EnsureTradeFeeScheduleAsync(
        ApplicationDbContext db,
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string currency = "USD";
        var exists = await db.TradeFeeSchedules.AnyAsync(
            row => row.TenantId == tenantId && row.QuoteCurrency == currency, cancellationToken);
        if (exists)
        {
            return;
        }

        var cutOff = await TradeFeeCutOff.ForAsync(
            db, tenantId, currency, TradeFeeCutOff.Today(TimeProvider.System), cancellationToken);
        var schedule = TradeFeeSchedule.Create(
            tenantId,
            Currency.Create(currency, "United States Dollar", 2),
            cutOff.AddDays(1),
            10m,
            null,
            [new FeeBand(0m, 0.5m), new FeeBand(10000m, 0.3m)],
            cutOff);
        schedule.Created = TimeProvider.System.GetUtcNow();
        schedule.CreatedBy = CreatedBy;
        db.TradeFeeSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);
    }


    /// <summary>
    /// Advisory-fee-accrual §9.1: one advisory fee schedule per currency in the demo tenant from 2026-01-01, 1.00 % from 0
    /// and 0.75 % from 500,000, written as a row (the command refuses a past first day) and only where no row of that
    /// tenant, currency and date exists. The run makes the accruals.
    /// </summary>
    internal static async Task EnsureAdvisoryFeeSchedulesAsync(
        ApplicationDbContext db,
        int tenantId,
        CancellationToken cancellationToken)
    {
        await EnsureAdvisoryFeeScheduleAsync(db, tenantId, "NZD", "New Zealand Dollar", cancellationToken);
        await EnsureAdvisoryFeeScheduleAsync(db, tenantId, "USD", "United States Dollar", cancellationToken);
    }

    private static async Task EnsureAdvisoryFeeScheduleAsync(
        ApplicationDbContext db,
        int tenantId,
        string currency,
        string currencyName,
        CancellationToken cancellationToken)
    {
        var effectiveFrom = new DateOnly(2026, 1, 1);
        if (await db.AdvisoryFeeSchedules.AnyAsync(
                row => row.TenantId == tenantId && row.Currency == currency && row.EffectiveFrom == effectiveFrom, cancellationToken))
        {
            return;
        }

        var schedule = AdvisoryFeeSchedule.Create(
            tenantId, Currency.Create(currency, currencyName, 2), effectiveFrom,
            [new FeeBand(0m, 1m), new FeeBand(500000m, 0.75m)], effectiveFrom.AddDays(-1));
        schedule.Created = TimeProvider.System.GetUtcNow();
        schedule.CreatedBy = CreatedBy;
        db.AdvisoryFeeSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);
    }
}
