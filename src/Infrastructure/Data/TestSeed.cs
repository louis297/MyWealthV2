using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Application.Instruments;
using MyWealthV2.Application.Interest.RateSchedules;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Common;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Accounts;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data;

public static class TestSeed
{
    public const string CreatedBy = "system";

    public const string DemoCustomerEmail = "customer@localhost";

    public const string DemoCustomerName = "Demo Customer";

    public const string SecondCustomerEmail = "customer2@localhost";

    public const string SecondCustomerName = "Demo Customer 2";

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        await EnsureFxRatesAsync(db, cancellationToken);
        foreach (var firm in Firms)
        {
            await SeedFirmAsync(services, db, firm, cancellationToken);
        }
    }

    public static async Task SeedAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        await EnsureFxRatesAsync(db, cancellationToken);
        foreach (var firm in Firms)
        {
            await SeedFirmAsync(services: null, db, firm, cancellationToken);
        }
    }

    private static readonly (string BaseCurrency, string QuoteCurrency, decimal Rate)[] SeedRates =
    [
        ("USD", "NZD", 1.50000000m),
        ("USD", "AUD", 1.40000000m),
        ("USD", "EUR", 0.90000000m),
        ("USD", "GBP", 0.80000000m),
        ("USD", "JPY", 150.00000000m),
        ("NZD", "USD", 0.66666667m),
        ("AUD", "USD", 0.71428571m),
        ("EUR", "USD", 1.11111111m),
        ("GBP", "USD", 1.25000000m),
        ("JPY", "USD", 0.00666667m)
    ];

    private static async Task EnsureFxRatesAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        var asOf = new DateOnly(2026, 1, 1);
        var existing = await db.FxRates
            .Where(row => row.AsOfDate == asOf)
            .Select(row => new { row.BaseCurrency, row.QuoteCurrency })
            .ToListAsync(cancellationToken);
        var known = existing
            .Select(row => $"{row.BaseCurrency.Trim()}|{row.QuoteCurrency.Trim()}")
            .ToHashSet(StringComparer.Ordinal);

        foreach (var pair in SeedRates)
        {
            if (!known.Add($"{pair.BaseCurrency}|{pair.QuoteCurrency}"))
            {
                continue;
            }

            db.FxRates.Add(new FxRate
            {
                BaseCurrency = pair.BaseCurrency,
                QuoteCurrency = pair.QuoteCurrency,
                Rate = pair.Rate,
                AsOfDate = asOf,
                Source = "Frankfurter",
                FetchedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await EnsureFxRateHistoryAsync(db, cancellationToken);
    }

    /// <summary>Valuation run §9.1: the first day of the seeded price and rate history.</summary>
    /// <summary>The date of the seeded opening prices and rates.</summary>
    private static readonly DateOnly OpeningPriceDate = new(2026, 1, 1);

    private static readonly DateOnly HistoryFrom = new(2026, 1, 2);

    /// <summary>Valuation run §9.1: the last day of the seeded history, on which every row equals its 2026-01-01 row.</summary>
    private static readonly DateOnly HistoryTo = new(2026, 3, 31);

    private static readonly int[] HistoryPattern = [0, 1, 2, 1, 0, -1, -2, -1];

    /// <summary>Valuation run §9.1: the fixed daily pattern of the history, a factor within 2 % of 1 that is 1 on
    /// <see cref="HistoryTo"/>, so two seeds write the same rows and the latest row is the opening price again.</summary>
    private static decimal HistoryFactor(DateOnly day) =>
        1m + 0.01m * HistoryPattern[(HistoryTo.DayNumber - day.DayNumber) % HistoryPattern.Length];

    private static IEnumerable<DateOnly> HistoryDays()
    {
        for (var day = HistoryFrom; day <= HistoryTo; day = day.AddDays(1))
        {
            yield return day;
        }
    }

    /// <summary>Valuation run §9.1: one rate per calendar day of the history for each pair seeded on 2026-01-01,
    /// written only where no row of that pair and date exists. A pair into USD moves the other way.</summary>
    private static async Task EnsureFxRateHistoryAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        var existing = await db.FxRates
            .Where(row => row.AsOfDate >= HistoryFrom && row.AsOfDate <= HistoryTo)
            .Select(row => new { row.BaseCurrency, row.QuoteCurrency, row.AsOfDate })
            .ToListAsync(cancellationToken);
        var known = existing
            .Select(row => $"{row.BaseCurrency.Trim()}|{row.QuoteCurrency.Trim()}|{row.AsOfDate:yyyy-MM-dd}")
            .ToHashSet(StringComparer.Ordinal);
        foreach (var pair in SeedRates)
        {
            foreach (var day in HistoryDays())
            {
                if (!known.Add($"{pair.BaseCurrency}|{pair.QuoteCurrency}|{day:yyyy-MM-dd}"))
                {
                    continue;
                }

                var rate = pair.QuoteCurrency == "USD" ? pair.Rate / HistoryFactor(day) : pair.Rate * HistoryFactor(day);
                db.FxRates.Add(new FxRate
                {
                    BaseCurrency = pair.BaseCurrency,
                    QuoteCurrency = pair.QuoteCurrency,
                    Rate = decimal.Round(rate, 8, MidpointRounding.AwayFromZero),
                    AsOfDate = day,
                    Source = "Frankfurter",
                    FetchedAt = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Valuation run §9.1: one price per weekday of the history for an instrument with a seeded price that
    /// no market data connection serves, written only where no row of that instrument and date exists, so real bars
    /// the price job already stored stay.</summary>
    private static async Task EnsurePriceHistoryAsync(
        ApplicationDbContext db,
        int instrumentId,
        decimal openingPrice,
        CancellationToken cancellationToken)
    {
        var known = (await db.InstrumentPrices
                .Where(row => row.InstrumentId == instrumentId && row.AsOfDate >= HistoryFrom && row.AsOfDate <= HistoryTo)
                .Select(row => row.AsOfDate)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        foreach (var day in HistoryDays().Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday))
        {
            if (known.Contains(day))
            {
                continue;
            }

            db.InstrumentPrices.Add(new InstrumentPrice
            {
                InstrumentId = instrumentId,
                Price = decimal.Round(openingPrice * HistoryFactor(day), 2, MidpointRounding.AwayFromZero),
                AsOfDate = day,
                Source = "EODHD",
                FetchedAt = new DateTimeOffset(day.AddDays(1).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero)
            });
        }
    }

    private readonly record struct SeedFirm(
        string TenantCode,
        string TenantAdminEmail,
        string AdviserEmail,
        string CustomerEmail,
        string CustomerName);

    private static readonly SeedFirm[] Firms =
    [
        new(
            DevelopmentIdentitySeeder.DemoTenantCode,
            DevelopmentIdentitySeeder.TenantAdminEmail,
            DevelopmentIdentitySeeder.AdviserEmail,
            DemoCustomerEmail,
            DemoCustomerName),
        new(
            DevelopmentIdentitySeeder.SecondTenantCode,
            DevelopmentIdentitySeeder.SecondTenantAdminEmail,
            DevelopmentIdentitySeeder.SecondAdviserEmail,
            SecondCustomerEmail,
            SecondCustomerName),
    ];

    private readonly record struct SeedInstrument(
        string Symbol,
        string Name,
        string QuoteCurrency,
        bool Active,
        decimal? Price,
        string? IssuerCountry = null,
        FifTreatment Treatment = FifTreatment.NotClassified,
        string? Note = null,
        string? FirstYearNote = null,
        AssetCategory? Category = null);

    private const string SimulatedSuffix = ".SIM";
    private const string SimulatorSource = "Simulator";

    private static readonly SeedInstrument[] Catalog =
    [
        .. DemoCatalog.Instruments.Select(item => new SeedInstrument(
            item.Symbol, item.Name, item.QuoteCurrency, true, item.OpeningPrice, item.IssuerCountry, item.Treatment, item.Note,
            item.FirstYearNote, item.Category)),
        // Instrument-tax-attributes R25: the disabled row stays not classified, and not categorised (portfolio-purpose R31).
        new("NZD-CASH", "Demo disabled cash proxy", "NZD", false, null),

        // Simulated instruments §9.1: the simulator's standing instruments, so a host without the simulator still
        // has a price. A market data connection with suffix .SIM prices them from then on.
        // Instrument-tax-attributes R25: fixtures, so a Custodial account holds a classified Instrument of each kind.
        .. SeedBase.SimulatedInstruments.Select(item => new SeedInstrument(
            item.Symbol, item.Name, item.QuoteCurrency, true, item.OpeningPrice, item.IssuerCountry, item.Treatment,
            Category: item.Category))
    ];

    private static async Task SeedFirmAsync(
        IServiceProvider? services,
        ApplicationDbContext db,
        SeedFirm firm,
        CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(
            row => row.Code == firm.TenantCode, cancellationToken);
        if (tenant is null)
        {
            return;
        }

        await EnsureReportGrantsAsync(db, tenant.Id, cancellationToken);
        // Customer-statement R37: the demo tenant gets the demo firm details when it has none.
        if (tenant.Code == DemoCatalog.TenantCode && DemoCatalog.EnsureFirmDetails(tenant))
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        await EnsureCatalogAsync(db, tenant.Id, cancellationToken);
        await SeedBase.EnsureClientMoneyAccountsAsync(db, tenant, cancellationToken);
        await SeedBase.EnsureSafekeepingAccountsAsync(db, tenant, cancellationToken);

        if (services is not null)
        {
            await EnsureCustomerAsync(services, db, tenant, firm, cancellationToken);
        }

        await EnsureAccountsAsync(db, tenant.Id, firm.CustomerEmail, cancellationToken);
        await EnsureDueDiligenceAsync(db, tenant, firm, cancellationToken);
        await EnsureScreeningAsync(db, tenant, firm, cancellationToken);
        await SeedBase.EnsureTradeFeeScheduleAsync(db, tenant.Id, cancellationToken);
        await EnsureNominatedBankAccountAsync(db, tenant, firm, cancellationToken);
        if (firm.TenantCode == DevelopmentIdentitySeeder.DemoTenantCode)
        {
            await EnsureInterestRateScheduleAsync(db, tenant.Id, "USD", "United States Dollar", [new FeeBand(0m, 3m), new FeeBand(100000m, 2m)], cancellationToken);
            await EnsureInterestRateScheduleAsync(db, tenant.Id, "NZD", "New Zealand Dollar", [new FeeBand(0m, 3.5m)], cancellationToken);
            await EnsureTaxProfileAsync(db, tenant, firm, cancellationToken);
            await SeedBase.EnsureAdvisoryFeeSchedulesAsync(db, tenant.Id, cancellationToken);
        }
    }

    /// <summary>
    /// Interest run §9.1: one interest rate schedule per currency in the demo tenant, from the day after the cut-off
    /// date at seed time, so it obeys interest-run R13. Idempotent per (tenant, currency).
    /// </summary>
    private static async Task EnsureInterestRateScheduleAsync(
        ApplicationDbContext db,
        int tenantId,
        string currency,
        string currencyName,
        FeeBand[] bands,
        CancellationToken cancellationToken)
    {
        if (await db.InterestRateSchedules.AnyAsync(row => row.TenantId == tenantId && row.Currency == currency, cancellationToken))
        {
            return;
        }

        var cutOff = await InterestCutOff.ForAsync(db, tenantId, currency, InterestCutOff.Today(TimeProvider.System), cancellationToken);
        var schedule = InterestRateSchedule.Create(tenantId, Currency.Create(currency, currencyName, 2), cutOff.AddDays(1), bands, cutOff);
        schedule.Created = TimeProvider.System.GetUtcNow();
        schedule.CreatedBy = CreatedBy;
        db.InterestRateSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Due-diligence-decision §9.1: the Customer of each demo firm gets an approved due diligence record, so the data
    /// reads true beside the Custodial demo account, which is written through the Domain factory and does not pass the
    /// gate. Invented particulars, one passport as fields with an invented number and no copy, a verification by the
    /// firm's Adviser, submitted by the Adviser and approved by the firm's TenantAdmin with the rating Low. Idempotent on
    /// the Customer having a record; skipped while a person is missing.
    /// </summary>
    private static async Task EnsureDueDiligenceAsync(
        ApplicationDbContext db,
        Tenant tenant,
        SeedFirm firm,
        CancellationToken cancellationToken)
    {
        var people = await db.DomainUsers
            .Where(row => row.TenantId == tenant.Id
                          && (row.Email == firm.TenantAdminEmail || row.Email == firm.AdviserEmail || row.Email == firm.CustomerEmail))
            .ToListAsync(cancellationToken);
        var admin = people.SingleOrDefault(row => row.Email == firm.TenantAdminEmail);
        var adviser = people.SingleOrDefault(row => row.Email == firm.AdviserEmail);
        var customer = people.SingleOrDefault(row => row.Email == firm.CustomerEmail);
        if (admin is null || adviser is null || customer is null
            || await db.DueDiligenceRecords.AnyAsync(row => row.CustomerId == customer.Id, cancellationToken))
        {
            return;
        }

        var at = TimeProvider.System.GetUtcNow();
        var today = DateOnly.FromDateTime(at.UtcDateTime);
        var space = customer.Name.IndexOf(' ', StringComparison.Ordinal);
        var particulars = PersonParticulars.Create(
            space < 0 ? null : customer.Name[..space],
            null,
            space < 0 ? customer.Name : customer.Name[(space + 1)..],
            new DateOnly(1980, 6, 15),
            Address.Create(["1 Demo Street", "Wellington 6011"], "NZ"),
            today);
        var record = DueDiligenceRecord.Open(tenant.Id, customer.Id, HolderKind.Individual, adviser.Id, at);
        record.Prepare(
            HolderKind.Individual,
            particulars,
            DueDiligenceRelationship.Create(
                "Long-term savings in a managed portfolio.", "Salary and savings.", null, "A deposit each month."),
            adviser.Id,
            at);
        StampRecord(record);
        db.DueDiligenceRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);

        var party = record.CustomerParty;
        var passport = IdentityDocument.Record(
            tenant.Id, party.Id, IdentityDocumentType.Passport, null, "NZ", $"DM{customer.Id:000000}",
            new DateOnly(2022, 5, 4), new DateOnly(2032, 5, 4), null, adviser.Id, at);
        passport.Created = at;
        passport.CreatedBy = CreatedBy;
        db.IdentityDocuments.Add(passport);
        await db.SaveChangesAsync(cancellationToken);

        var verification = IdentityVerification.Record(
            tenant.Id, party.Id, record.CurrentSubmission.Id, particulars,
            [VerifiedParticular.Name, VerifiedParticular.DateOfBirth], VerificationMethod.InPerson, [passport], today,
            null, null, null, adviser.Id, adviser.Name, at);
        verification.Created = at;
        verification.CreatedBy = CreatedBy;
        db.IdentityVerifications.Add(verification);
        await db.SaveChangesAsync(cancellationToken);

        var submitter = new DueDiligenceActor(adviser.Id, adviser.Name);
        record.Submit(submitter, at, anythingUnverified: false, [verification.Id]);
        record.Approve(
            new DueDiligenceActor(admin.Id, admin.Name), at, DueDiligenceLevel.Standard, RiskRating.StartingList[0],
            "Demo Customer: New Zealand resident, salary earner, deposits as expected.", null, submitter);
        db.MarkModified(record);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Due-diligence-screening §9.1: the Customer of each demo firm, whose record is approved, gets one own search by the
    /// firm's TenantAdmin with no hit, so that the data reads true. Idempotent on the Customer having a screening.
    /// </summary>
    private static async Task EnsureScreeningAsync(
        ApplicationDbContext db,
        Tenant tenant,
        SeedFirm firm,
        CancellationToken cancellationToken)
    {
        var people = await db.DomainUsers
            .Where(row => row.TenantId == tenant.Id && (row.Email == firm.TenantAdminEmail || row.Email == firm.CustomerEmail))
            .ToListAsync(cancellationToken);
        var admin = people.SingleOrDefault(row => row.Email == firm.TenantAdminEmail);
        var customer = people.SingleOrDefault(row => row.Email == firm.CustomerEmail);
        if (admin is null || customer is null)
        {
            return;
        }

        var record = await db.DueDiligenceRecords
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .SingleOrDefaultAsync(row => row.CustomerId == customer.Id, cancellationToken);
        if (record is not { Status: DueDiligenceSubmissionStatus.Approved }
            || await db.DueDiligenceScreenings.AnyAsync(row => row.RecordId == record.Id, cancellationToken))
        {
            return;
        }

        var at = TimeProvider.System.GetUtcNow();
        var party = record.CustomerParty;
        var screening = DueDiligenceScreening.OwnSearch(
            tenant.Id, record.Id, party.Id, record.CurrentSubmission.Id, record.CurrentSubmission.ParticularsOf(party),
            RichSeeding.RichSeedDueDiligence.OwnSearchText, DateOnly.FromDateTime(at.UtcDateTime),
            new DueDiligenceActor(admin.Id, admin.Name), at);
        screening.Created = at;
        screening.CreatedBy = CreatedBy;
        db.DueDiligenceScreenings.Add(screening);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void StampRecord(DueDiligenceRecord record)
    {
        record.Created = TimeProvider.System.GetUtcNow();
        record.CreatedBy = CreatedBy;
        foreach (var submission in record.Submissions)
        {
            submission.Created = record.Created;
            submission.CreatedBy = CreatedBy;
        }

        foreach (var party in record.Parties)
        {
            party.Created = record.Created;
            party.CreatedBy = CreatedBy;
        }
    }

    /// <summary>Interest run §9.1: the demo Customer's tax profile, IRD number held and 17.5 % chosen, saved by the demo
    /// TenantAdmin. The other seeded Customers stay not provided. Skipped while either person is missing.</summary>
    private static async Task EnsureTaxProfileAsync(
        ApplicationDbContext db,
        Tenant tenant,
        SeedFirm firm,
        CancellationToken cancellationToken)
    {
        var people = await db.DomainUsers
            .Where(row => row.TenantId == tenant.Id && (row.Email == firm.TenantAdminEmail || row.Email == firm.CustomerEmail))
            .ToListAsync(cancellationToken);
        var admin = people.SingleOrDefault(row => row.Email == firm.TenantAdminEmail);
        var customer = people.SingleOrDefault(row => row.Email == firm.CustomerEmail);
        if (admin is null || customer is null
            || await db.CustomerTaxProfiles.AnyAsync(row => row.UserId == customer.Id, cancellationToken))
        {
            return;
        }

        var profile = CustomerTaxProfile.Create(
            tenant.Id, customer.Id, TaxResidency.NewZealand, true, 17.5m, admin.Id, TimeProvider.System.GetUtcNow());
        profile.Created = TimeProvider.System.GetUtcNow();
        profile.CreatedBy = CreatedBy;
        db.CustomerTaxProfiles.Add(profile);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The account number of the seeded nominated bank account (withdrawals §9.1).</summary>
    public const string SeededPayeeAccountNumber = "SIM-PAYEE-0001";

    /// <summary>
    /// One Verified USD nominated bank account for the firm's Customer (withdrawals §9.1), added by the firm's Adviser
    /// and verified by its TenantAdmin, so a withdrawal can be requested in Development without a check first.
    /// Idempotent on (Customer, account number); skipped while any of the three people is missing.
    /// </summary>
    private static async Task EnsureNominatedBankAccountAsync(
        ApplicationDbContext db,
        Tenant tenant,
        SeedFirm firm,
        CancellationToken cancellationToken)
    {
        var people = await db.DomainUsers
            .Where(row => row.TenantId == tenant.Id
                          && (row.Email == firm.TenantAdminEmail || row.Email == firm.AdviserEmail || row.Email == firm.CustomerEmail))
            .ToListAsync(cancellationToken);
        var admin = people.SingleOrDefault(row => row.Email == firm.TenantAdminEmail);
        var adviser = people.SingleOrDefault(row => row.Email == firm.AdviserEmail);
        var customer = people.SingleOrDefault(row => row.Email == firm.CustomerEmail);
        if (admin is null || adviser is null || customer is null)
        {
            return;
        }

        var exists = await db.NominatedBankAccounts.AnyAsync(
            row => row.CustomerId == customer.Id && row.AccountNumber == SeededPayeeAccountNumber, cancellationToken);
        if (exists)
        {
            return;
        }

        var usd = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == "USD", cancellationToken);
        var now = TimeProvider.System.GetUtcNow();
        var row = NominatedBankAccount.Add(
            tenant.Id, customer.Id, usd, "Simulator Bank", customer.Name, SeededPayeeAccountNumber, adviser.Id, now);
        row.Verify(admin.Id, "Seeded for Development: no evidence was checked.", now);
        row.Created = now;
        row.CreatedBy = CreatedBy;
        db.NominatedBankAccounts.Add(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureCatalogAsync(
        ApplicationDbContext db,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var asOf = new DateOnly(2026, 1, 1);
        var fetchedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        foreach (var item in Catalog)
        {
            var currency = Currency.Create(item.QuoteCurrency, item.QuoteCurrency, 2);
            var instrument = await EnsureInstrumentAsync(
                db, tenantId, item.Symbol, item.Name, currency, item.Active, cancellationToken);
            if (item.IssuerCountry is { } country
                && DemoCatalog.Classify(
                    instrument, country, item.Treatment, item.FirstYearNote, item.Note, InstrumentTaxYears.Latest(TimeProvider.System),
                    CreatedBy) != DemoClassification.AlreadyClassified)
            {
                await db.SaveChangesAsync(cancellationToken);
            }

            if (item.Category is { } category && DemoCatalog.Categorise(instrument, category, CreatedBy))
            {
                await db.SaveChangesAsync(cancellationToken);
            }

            if (item.Price is not decimal price)
            {
                continue;
            }

            if (!item.Symbol.EndsWith(SimulatedSuffix, StringComparison.Ordinal))
            {
                await EnsurePriceHistoryAsync(db, instrument.Id, price, cancellationToken);
            }

            var stored = await db.InstrumentPrices.AnyAsync(
                row => row.InstrumentId == instrument.Id && row.AsOfDate == asOf,
                cancellationToken);
            if (stored)
            {
                continue;
            }

            db.InstrumentPrices.Add(new InstrumentPrice
            {
                InstrumentId = instrument.Id,
                Price = price,
                AsOfDate = asOf,
                Source = item.Symbol.EndsWith(SimulatedSuffix, StringComparison.Ordinal) ? SimulatorSource : "EODHD",
                FetchedAt = fetchedAt
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureReportGrantsAsync(
        ApplicationDbContext db,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var reports = await db.Reports
            .Where(row => DemoCatalog.ReportCodes.Contains(row.Code))
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);

        var added = false;
        foreach (var reportId in reports)
        {
            var granted = await db.TenantReports.AnyAsync(
                row => row.TenantId == tenantId && row.ReportId == reportId,
                cancellationToken);
            if (granted)
            {
                continue;
            }

            db.TenantReports.Add(TenantReport.Grant(tenantId, reportId));
            added = true;
        }

        if (added)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<Instrument> EnsureInstrumentAsync(
        ApplicationDbContext db,
        int tenantId,
        string symbol,
        string name,
        Currency quoteCurrency,
        bool enabled,
        CancellationToken cancellationToken)
    {
        var existing = await db.Instruments.Include(row => row.FifTreatments).Include(row => row.AssetCategories)
            .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.Symbol == symbol, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var instrument = Instrument.Create(tenantId, symbol, name, quoteCurrency);
        if (!enabled)
        {
            instrument.Disable();
        }

        instrument.Created = TimeProvider.System.GetUtcNow();
        instrument.CreatedBy = CreatedBy;
        db.Instruments.Add(instrument);
        await db.SaveChangesAsync(cancellationToken);
        return instrument;
    }

    private static async Task EnsureCustomerAsync(
        IServiceProvider services,
        ApplicationDbContext db,
        Tenant tenant,
        SeedFirm firm,
        CancellationToken cancellationToken)
    {
        var adviser = await db.DomainUsers.SingleOrDefaultAsync(
            row => row.TenantId == tenant.Id
                   && row.Role == UserRole.Adviser
                   && row.Email == firm.AdviserEmail,
            cancellationToken);
        if (adviser is null)
        {
            return;
        }

        if (await db.DomainUsers.AnyAsync(
                row => row.TenantId == tenant.Id && row.Email == firm.CustomerEmail, cancellationToken))
        {
            return;
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var publicId = Guid.NewGuid();
        var identityUser = new ApplicationUser
        {
            UserName = publicId.ToString(),
            Email = firm.CustomerEmail,
            EmailConfirmed = true,
            TenantId = tenant.Id
        };

        var result = await userManager.CreateAsync(
            identityUser, DevelopmentIdentitySeeder.AdviserPassword);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ", result.Errors.Select(error => error.Description)));
        }

        var customer = User.Create(
            UserRole.Customer,
            firm.CustomerName,
            firm.CustomerEmail,
            identityUser.Id,
            tenant.Id,
            adviser.Id,
            publicId: publicId);
        customer.Created = TimeProvider.System.GetUtcNow();
        customer.CreatedBy = CreatedBy;
        db.DomainUsers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureAccountsAsync(
        ApplicationDbContext db,
        int tenantId,
        string customerEmail,
        CancellationToken cancellationToken)
    {
        var customer = await db.DomainUsers.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Email == customerEmail, cancellationToken);
        if (customer is null)
        {
            return;
        }

        var usd = Currency.Create("USD", "United States Dollar", 2);
        var nzd = Currency.Create("NZD", "New Zealand Dollar", 2);

        await EnsureAccountAsync(
            db, tenantId, customer.Id, "Demo everyday bank", AccountType.Bank, CustodyMode.External, nzd, closed: false,
            cancellationToken);
        await EnsureAccountAsync(
            db, tenantId, customer.Id, "Demo brokerage", AccountType.Brokerage, CustodyMode.External, usd, closed: false,
            cancellationToken);
        await EnsureAccountAsync(
            db, tenantId, customer.Id, "Demo cash tin", AccountType.Cash, CustodyMode.External, nzd, closed: false,
            cancellationToken);
        await EnsureAccountAsync(
            db, tenantId, customer.Id, "Demo closed other", AccountType.Other, CustodyMode.External, nzd, closed: true,
            cancellationToken);
        await EnsureAccountAsync(
            db, tenantId, customer.Id, DemoCustodialName, AccountType.Brokerage, CustodyMode.Custodial, usd,
            closed: false, cancellationToken);
        await EnsureDemoEverydayTransferAsync(db, tenantId, customer.Id, cancellationToken);
        await EnsureDemoBrokerageOpeningAsync(db, tenantId, customer.Id, cancellationToken);
        await EnsureDemoBrokerageFundingAsync(db, tenantId, customer.Id, cancellationToken);
        await EnsureDemoBrokerageBuyAsync(db, tenantId, customer.Id, cancellationToken);
        await EnsureDemoBrokerageStockInAsync(db, tenantId, customer.Id, cancellationToken);
        await EnsureDemoBrokerageSplitAsync(db, tenantId, customer.Id, cancellationToken);
        await SyncDemoBrokerageHoldingAsync(db, tenantId, customer.Id, cancellationToken);
        await EnsureDemoCustodialAsync(db, tenantId, customer.Id, cancellationToken);
        await EnsureDemoPortfolioAsync(db, tenantId, customer.Id, cancellationToken);
    }

    private const string DemoCustodialName = "Demo custodial brokerage";
    private const string DemoCustodialFundingReference = "TestSeed-DemoCustodial-Funding";
    private const string DemoCustodialBuyVtiReference = "TestSeed-DemoCustodial-BuyVti";
    private const string DemoCustodialBuyAaplReference = "TestSeed-DemoCustodial-BuyAapl";
    private const string DemoCustodialSellVtiReference = "TestSeed-DemoCustodial-SellVti";
    private const string DemoCustodialTransferInReference = "TestSeed-DemoCustodial-TransferIn";

    /// <summary>
    /// Custody modes §9.1: the Custodial demo account is funded with one TransferIn and buys VTI and AAPL at the
    /// seeded prices, then its Holdings rows are synced. Each transaction is idempotent on its reference.
    /// </summary>
    private static async Task EnsureDemoCustodialAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await DemoCustodialAsync(db, customerId, cancellationToken);
        if (account is null)
        {
            return;
        }

        var nzdt = TimeSpan.FromHours(13);
        var fundedAt = new DateTimeOffset(2026, 1, 20, 10, 0, 0, nzdt);

        // Valuation run §9.1: opened on the UTC day of its funding, so a valuation run values it from then.
        if (account.Created != fundedAt)
        {
            account.Created = fundedAt;
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await ReferenceExistsAsync(db, account.Id, DemoCustodialFundingReference, cancellationToken))
        {
            var funding = Transaction.Post(
                tenantId,
                account.Id,
                TransactionType.TransferIn,
                20000m,
                account.Currency,
                fundedAt,
                "Demo custodial funding",
                DemoCustodialFundingReference,
                TransactionSource.Seed,
                currentCashSum: await CashSumAsync(db, account.Id, cancellationToken),
                existingTransactionCount: 0);
            Stamp(funding, funding.CashLegs.Single());
            db.Transactions.Add(funding);
            await db.SaveChangesAsync(cancellationToken);
        }

        await EnsureDemoCustodialBuyAsync(
            db, tenantId, account, "VTI", 40m, new DateTimeOffset(2026, 1, 20, 10, 30, 0, nzdt),
            DemoCustodialBuyVtiReference, cancellationToken);
        await EnsureDemoCustodialBuyAsync(
            db, tenantId, account, "AAPL", 20m, new DateTimeOffset(2026, 1, 20, 11, 0, 0, nzdt),
            DemoCustodialBuyAaplReference, cancellationToken);
        await EnsureDemoCustodialSellAsync(
            db, tenantId, account, "VTI", 10m, new DateTimeOffset(2026, 2, 17, 10, 0, 0, nzdt),
            DemoCustodialSellVtiReference, cancellationToken);
        if (!await ReferenceExistsAsync(db, account.Id, DemoCustodialTransferInReference, cancellationToken))
        {
            var transfer = Transaction.Post(
                tenantId,
                account.Id,
                TransactionType.TransferIn,
                5000m,
                account.Currency,
                new DateTimeOffset(2026, 3, 3, 10, 0, 0, nzdt),
                "Demo custodial top-up",
                DemoCustodialTransferInReference,
                TransactionSource.Seed,
                currentCashSum: await CashSumAsync(db, account.Id, cancellationToken),
                existingTransactionCount: 1);
            Stamp(transfer, transfer.CashLegs.Single());
            db.Transactions.Add(transfer);
            await db.SaveChangesAsync(cancellationToken);
        }

        await SyncHoldingAsync(db, tenantId, account, "VTI", cancellationToken);
        await SyncHoldingAsync(db, tenantId, account, "AAPL", cancellationToken);
    }

    /// <summary>Valuation run §9.1: a Sell at the stored price of its UTC day, so the history has a trade to value
    /// around. Idempotent on its reference.</summary>
    private static async Task EnsureDemoCustodialSellAsync(
        ApplicationDbContext db,
        int tenantId,
        Account account,
        string symbol,
        decimal quantity,
        DateTimeOffset bookedAt,
        string reference,
        CancellationToken cancellationToken)
    {
        if (await ReferenceExistsAsync(db, account.Id, reference, cancellationToken))
        {
            return;
        }

        var instrument = await db.Instruments.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Symbol == symbol, cancellationToken);
        if (instrument is null
            || !string.Equals(instrument.QuoteCurrency.Trim(), account.Currency.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var asOf = DateOnly.FromDateTime(bookedAt.UtcDateTime);
        var stored = await db.InstrumentPrices.AsNoTracking()
            .Where(row => row.InstrumentId == instrument.Id && row.AsOfDate <= asOf)
            .OrderByDescending(row => row.AsOfDate)
            .FirstOrDefaultAsync(cancellationToken);
        var legs = await db.TransactionSecurityLegs
            .Where(leg => leg.AccountId == account.Id && leg.InstrumentId == instrument.Id)
            .Select(leg => new { leg.Quantity, leg.CostAmount })
            .ToListAsync(cancellationToken);
        var held = legs.Sum(leg => leg.Quantity);
        if (stored is null || held < quantity)
        {
            return;
        }

        var transaction = Transaction.PostSell(
            tenantId,
            account.Id,
            account.Type,
            account.Currency,
            instrument.Id,
            quantity,
            Money.Create(stored.Price, instrument.QuoteCurrency.Trim()),
            fxRate: 1m,
            bookedAt,
            memo: "Demo custodial sell",
            reference: reference,
            TransactionSource.Seed,
            currentCashSum: await CashSumAsync(db, account.Id, cancellationToken),
            currentQuantity: held,
            currentCost: legs.Sum(leg => leg.CostAmount));
        Stamp(transaction, transaction.CashLegs.Single());
        foreach (var leg in transaction.SecurityLegs)
        {
            Stamp(leg);
        }

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureDemoCustodialBuyAsync(
        ApplicationDbContext db,
        int tenantId,
        Account account,
        string symbol,
        decimal quantity,
        DateTimeOffset bookedAt,
        string reference,
        CancellationToken cancellationToken)
    {
        if (await ReferenceExistsAsync(db, account.Id, reference, cancellationToken))
        {
            return;
        }

        var instrument = await db.Instruments.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Symbol == symbol, cancellationToken);
        // At the seeded price of 2026-01-01, not the history of valuation run §9.1, so the buy is the same however
        // many history rows a database already holds.
        var stored = instrument is null
            ? null
            : await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == instrument.Id && row.AsOfDate <= OpeningPriceDate)
                .OrderByDescending(row => row.AsOfDate)
                .FirstOrDefaultAsync(cancellationToken);
        if (instrument is null || stored is null
            || !string.Equals(instrument.QuoteCurrency.Trim(), account.Currency.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var transaction = Transaction.PostBuy(
            tenantId,
            account.Id,
            account.Type,
            account.Currency,
            instrument.Id,
            quantity,
            Money.Create(stored.Price, instrument.QuoteCurrency.Trim()),
            fxRate: 1m,
            bookedAt,
            memo: "Demo custodial buy",
            reference: reference,
            TransactionSource.Seed,
            currentCashSum: await CashSumAsync(db, account.Id, cancellationToken));
        Stamp(transaction, transaction.CashLegs.Single());
        foreach (var leg in transaction.SecurityLegs)
        {
            Stamp(leg);
        }

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static Task<Account?> DemoCustodialAsync(
        ApplicationDbContext db,
        int customerId,
        CancellationToken cancellationToken) =>
        db.Accounts.SingleOrDefaultAsync(
            row => row.CustomerId == customerId && row.Name == DemoCustodialName, cancellationToken);

    /// <summary>Portfolio-purpose R32: states the purpose of a portfolio of this seed that has none stated.</summary>
    private static async Task EnsurePurposeAsync(
        ApplicationDbContext db, Portfolio portfolio, DemoPortfolioPurpose purpose, CancellationToken cancellationToken)
    {
        if (portfolio.HasPurpose)
        {
            return;
        }

        portfolio.StatePurpose(
            purpose.Description,
            purpose.Objective,
            await purpose.SuitedProfilesOfAsync(db, portfolio.TenantId, cancellationToken),
            TimeProvider.System.GetUtcNow());
        foreach (var row in portfolio.SuitedProfiles)
        {
            row.CreatedBy ??= CreatedBy;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureDemoPortfolioAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var portfolio = await db.Portfolios.Include(row => row.SuitedProfiles).SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Name == "Demo Growth", cancellationToken);
        if (portfolio is null)
        {
            var vti = await db.Instruments.SingleOrDefaultAsync(
                row => row.TenantId == tenantId && row.Symbol == "VTI", cancellationToken);
            if (vti is null)
            {
                return;
            }

            portfolio = Portfolio.Create(
                tenantId,
                "Demo Growth",
                Currency.Create("USD", "United States Dollar", 2),
                [(vti.Id, 100m)]);
            var created = TimeProvider.System.GetUtcNow();
            portfolio.Created = created;
            portfolio.CreatedBy = CreatedBy;
            db.Portfolios.Add(portfolio);
            await db.SaveChangesAsync(cancellationToken);
        }

        await EnsurePurposeAsync(db, portfolio, DemoPortfolioPurpose.DemoGrowth, cancellationToken);

        var account = await DemoCustodialAsync(db, customerId, cancellationToken);
        if (account is null)
        {
            return;
        }

        var assigned = await db.AccountPortfolioAssignments.AnyAsync(
            row => row.AccountId == account.Id && row.Status == AssignmentStatus.Active,
            cancellationToken);
        if (assigned)
        {
            return;
        }

        var assignment = AccountPortfolioAssignment.Assign(
            null, tenantId, account.Id, portfolio.Id, CreatedBy, TimeProvider.System.GetUtcNow());
        assignment.Created = TimeProvider.System.GetUtcNow();
        assignment.CreatedBy = CreatedBy;
        db.AccountPortfolioAssignments.Add(assignment);
        await db.SaveChangesAsync(cancellationToken);
    }

    private const string DemoBrokerageOpeningReference = "TestSeed-DemoBrokerage-OpeningHoldings";

    private static async Task EnsureDemoBrokerageOpeningAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await db.Accounts.SingleOrDefaultAsync(
            row => row.CustomerId == customerId && row.Name == "Demo brokerage", cancellationToken);
        if (account is null)
        {
            return;
        }

        var exists = await ReferenceExistsAsync(db, account.Id, DemoBrokerageOpeningReference, cancellationToken);
        if (exists)
        {
            return;
        }

        var vti = await db.Instruments.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Symbol == "VTI", cancellationToken);
        if (vti is null)
        {
            return;
        }

        var bookedAt = new DateTimeOffset(2026, 1, 15, 9, 30, 0, TimeSpan.FromHours(13));
        var transaction = Transaction.PostOpeningHoldings(
            tenantId,
            account.Id,
            account.Type,
            bookedAt,
            "Demo opening holdings",
            DemoBrokerageOpeningReference,
            TransactionSource.Seed,
            [OpeningSecurityLeg.Create(vti.Id, 10m, 2500.00m, vti.QuoteCurrency)]);
        var holding = Holding.Create(tenantId, account.Id, vti.Id, 10m, 2500.00m, vti.QuoteCurrency);
        var created = TimeProvider.System.GetUtcNow();
        transaction.Created = created;
        transaction.CreatedBy = CreatedBy;
        holding.Created = created;
        holding.CreatedBy = CreatedBy;
        foreach (var leg in transaction.SecurityLegs)
        {
            leg.Created = created;
            leg.CreatedBy = CreatedBy;
        }

        db.Transactions.Add(transaction);
        db.Holdings.Add(holding);
        await db.SaveChangesAsync(cancellationToken);
    }

    private const string DemoBrokerageFundingReference = "TestSeed-DemoBrokerage-Funding";
    private const string DemoBrokerageBuyReference = "TestSeed-DemoBrokerage-Buy";
    private const string DemoBrokerageStockInReference = "TestSeed-DemoBrokerage-StockIn";
    private const string DemoBrokerageSplitReference = "TestSeed-DemoBrokerage-Split";

    private static async Task EnsureDemoBrokerageFundingAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await DemoBrokerageAsync(db, customerId, cancellationToken);
        if (account is null || await ReferenceExistsAsync(db, account.Id, DemoBrokerageFundingReference, cancellationToken))
        {
            return;
        }

        var bookedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.FromHours(13));
        var transaction = Transaction.Post(
            tenantId,
            account.Id,
            TransactionType.TransferIn,
            1000m,
            account.Currency,
            bookedAt,
            "Demo brokerage funding",
            DemoBrokerageFundingReference,
            TransactionSource.Seed,
            currentCashSum: await CashSumAsync(db, account.Id, cancellationToken),
            existingTransactionCount: 1);
        Stamp(transaction, transaction.CashLegs.Single());
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureDemoBrokerageBuyAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await DemoBrokerageAsync(db, customerId, cancellationToken);
        if (account is null || await ReferenceExistsAsync(db, account.Id, DemoBrokerageBuyReference, cancellationToken))
        {
            return;
        }

        var vti = await db.Instruments.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Symbol == "VTI", cancellationToken);
        var bookedAt = new DateTimeOffset(2026, 1, 15, 10, 30, 0, TimeSpan.FromHours(13));
        var stored = vti is null
            ? null
            : await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == vti.Id && row.AsOfDate <= OpeningPriceDate)
                .OrderByDescending(row => row.AsOfDate)
                .FirstOrDefaultAsync(cancellationToken);
        if (vti is null || stored is null)
        {
            return;
        }

        var quote = vti.QuoteCurrency.Trim();
        if (!string.Equals(quote, account.Currency.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var price = Money.Create(stored.Price, quote);

        var transaction = Transaction.PostBuy(
            tenantId,
            account.Id,
            account.Type,
            account.Currency,
            vti.Id,
            quantity: 2m,
            price,
            fxRate: 1m,
            bookedAt,
            memo: "Demo brokerage buy",
            reference: DemoBrokerageBuyReference,
            TransactionSource.Seed,
            currentCashSum: await CashSumAsync(db, account.Id, cancellationToken));
        Stamp(transaction, transaction.CashLegs.Single());
        foreach (var leg in transaction.SecurityLegs)
        {
            Stamp(leg);
        }

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureDemoBrokerageStockInAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await DemoBrokerageAsync(db, customerId, cancellationToken);
        if (account is null || await ReferenceExistsAsync(db, account.Id, DemoBrokerageStockInReference, cancellationToken))
        {
            return;
        }

        var vti = await db.Instruments.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Symbol == "VTI", cancellationToken);
        if (vti is null)
        {
            return;
        }

        var bookedAt = new DateTimeOffset(2026, 1, 15, 11, 0, 0, TimeSpan.FromHours(13));
        var transaction = Transaction.PostStockIn(
            tenantId,
            account.Id,
            account.Type,
            vti.Id,
            quantity: 4m,
            cost: 800m,
            quoteCurrency: vti.QuoteCurrency,
            bookedAt,
            memo: "Demo brokerage stock in",
            reference: DemoBrokerageStockInReference,
            TransactionSource.Seed);
        Stamp(transaction);
        foreach (var leg in transaction.SecurityLegs)
        {
            Stamp(leg);
        }

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureDemoBrokerageSplitAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await DemoBrokerageAsync(db, customerId, cancellationToken);
        if (account is null || await ReferenceExistsAsync(db, account.Id, DemoBrokerageSplitReference, cancellationToken))
        {
            return;
        }

        var vti = await db.Instruments.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Symbol == "VTI", cancellationToken);
        if (vti is null)
        {
            return;
        }

        var legs = await (
            from leg in db.TransactionSecurityLegs
            where leg.AccountId == account.Id && leg.InstrumentId == vti.Id
            select new { leg.Quantity, leg.CostAmount }).ToListAsync(cancellationToken);
        if (legs.Count == 0)
        {
            return;
        }

        var quantity = legs.Sum(leg => leg.Quantity);
        var cost = legs.Sum(leg => leg.CostAmount);
        var bookedAt = new DateTimeOffset(2026, 1, 15, 11, 30, 0, TimeSpan.FromHours(13));
        var split = Transaction.PostSplit(
            tenantId,
            account.Id,
            account.Type,
            TransactionType.Split,
            vti.Id,
            newQuantity: quantity * 2m,
            quoteCurrency: vti.QuoteCurrency,
            bookedAt,
            memo: "Demo brokerage split",
            reference: DemoBrokerageSplitReference,
            TransactionSource.Seed,
            currentQuantity: quantity,
            currentCost: cost);
        Stamp(split);
        foreach (var leg in split.SecurityLegs)
        {
            Stamp(leg);
        }

        db.Transactions.Add(split);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SyncDemoBrokerageHoldingAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await DemoBrokerageAsync(db, customerId, cancellationToken);
        if (account is null)
        {
            return;
        }

        await SyncHoldingAsync(db, tenantId, account, "VTI", cancellationToken);
    }

    private static async Task SyncHoldingAsync(
        ApplicationDbContext db,
        int tenantId,
        Account account,
        string symbol,
        CancellationToken cancellationToken)
    {
        var instrument = await db.Instruments.SingleOrDefaultAsync(
            row => row.TenantId == tenantId && row.Symbol == symbol, cancellationToken);
        if (instrument is null)
        {
            return;
        }

        var legs = await (
            from leg in db.TransactionSecurityLegs
            where leg.AccountId == account.Id && leg.InstrumentId == instrument.Id
            select new { leg.Quantity, leg.CostAmount, leg.CostCurrency }).ToListAsync(cancellationToken);
        if (legs.Count == 0)
        {
            return;
        }

        var quantity = legs.Sum(leg => leg.Quantity);
        var cost = legs.Sum(leg => leg.CostAmount);
        var currency = legs[0].CostCurrency;
        var holding = await db.Holdings.SingleOrDefaultAsync(
            row => row.AccountId == account.Id && row.InstrumentId == instrument.Id, cancellationToken);
        if (holding is null)
        {
            holding = Holding.Create(tenantId, account.Id, instrument.Id, quantity, cost, currency);
            Stamp(holding);
            db.Holdings.Add(holding);
        }
        else if (holding.ReplaceTotals(quantity, cost, currency))
        {
            db.Holdings.Remove(holding);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static Task<Account?> DemoBrokerageAsync(
        ApplicationDbContext db,
        int customerId,
        CancellationToken cancellationToken) =>
        db.Accounts.SingleOrDefaultAsync(
            row => row.CustomerId == customerId && row.Name == "Demo brokerage", cancellationToken);

    private static Task<bool> ReferenceExistsAsync(
        ApplicationDbContext db,
        int accountId,
        string reference,
        CancellationToken cancellationToken) =>
        db.Transactions.AnyAsync(
            row => row.Reference == reference
                   && (row.CashLegs.Any(leg => leg.AccountId == accountId)
                       || row.SecurityLegs.Any(leg => leg.AccountId == accountId)),
            cancellationToken);

    private static Task<decimal> CashSumAsync(
        ApplicationDbContext db,
        int accountId,
        CancellationToken cancellationToken) =>
        (from leg in db.TransactionCashLegs
         where leg.AccountId == accountId
         select leg.Amount).SumAsync(cancellationToken);

    private static void Stamp(params BaseAuditableEntity[] entities)
    {
        var created = TimeProvider.System.GetUtcNow();
        foreach (var entity in entities)
        {
            entity.Created = created;
            entity.CreatedBy = CreatedBy;
        }
    }

    private const string DemoEverydayBankTransferReference = "TestSeed-DemoEverydayBank-OpeningTransfer";

    private static async Task EnsureDemoEverydayTransferAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var account = await db.Accounts.SingleOrDefaultAsync(
            row => row.CustomerId == customerId && row.Name == "Demo everyday bank", cancellationToken);
        if (account is null)
        {
            return;
        }

        var exists = await ReferenceExistsAsync(db, account.Id, DemoEverydayBankTransferReference, cancellationToken);
        if (exists)
        {
            return;
        }

        var bookedAt = new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.FromHours(13));
        var transaction = Transaction.Post(
            tenantId,
            account.Id,
            TransactionType.TransferIn,
            100m,
            account.Currency,
            bookedAt,
            "Demo opening transfer",
            DemoEverydayBankTransferReference,
            TransactionSource.Seed,
            currentCashSum: 0m,
            existingTransactionCount: 0);
        var created = TimeProvider.System.GetUtcNow();
        transaction.Created = created;
        transaction.CreatedBy = CreatedBy;
        transaction.CashLegs.Single().Created = created;
        transaction.CashLegs.Single().CreatedBy = CreatedBy;
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureAccountAsync(
        ApplicationDbContext db,
        int tenantId,
        int customerId,
        string name,
        AccountType type,
        CustodyMode custodyMode,
        Currency currency,
        bool closed,
        CancellationToken cancellationToken)
    {
        var existing = await db.Accounts.SingleOrDefaultAsync(
            row => row.CustomerId == customerId && row.Name == name, cancellationToken);
        if (existing is not null)
        {
            return;
        }

        var depositReference = custodyMode == CustodyMode.Custodial
            ? DepositReference.Generate(CryptoRandomSymbols.Instance)
            : null;
        var account = Account.Create(tenantId, customerId, name, type, custodyMode, currency, depositReference);
        if (closed)
        {
            account.Close();
        }

        account.Created = TimeProvider.System.GetUtcNow();
        account.CreatedBy = CreatedBy;
        db.Accounts.Add(account);
        await db.SaveChangesAsync(cancellationToken);
    }
}
