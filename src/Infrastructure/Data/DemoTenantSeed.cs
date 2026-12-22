using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Broker;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Instruments;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Infrastructure.Data;

/// <summary>
/// The demo seed (demo-tenant-seed R4–R12): creates the demo tenant, its demo catalog and its
/// report grants when missing, and sets the demo firm details when the tenant has none (customer-statement R37). Never changes an existing row, except that it classifies a demo catalog instrument
/// with no tax attribute and adds the row of tax year 2026 to one as an earlier seed wrote it (instrument-tax-attributes
/// R24, demo-catalog-tax-years R4 to R6). One transaction per run.
/// The caller reloads the currency catalog first.
/// </summary>
public static class DemoTenantSeed
{
    public const string CreatedBy = "system";

    public const string Argument = "--seed-demo";

    public static bool IsRequested(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Argument, StringComparison.Ordinal);

    private const string ReportingCurrency = "USD";

    /// <summary>Orders §9.1: the broker connection a seeded tenant gets when it is configured on the host.</summary>
    public const string BrokerConnection = "simulator";

    /// <summary>Due-diligence-screening §9.1: the screening connection a seeded tenant gets when it is configured on the
    /// host.</summary>
    public const string ScreeningConnection = "simulator";

    /// <summary>Due-diligence-identity-checks §9.1: the identity check connection a seeded tenant gets when it is
    /// configured on the host.</summary>
    public const string IdentityCheckConnection = "simulator";

    public static async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var currencies = services.GetRequiredService<ICurrencyCatalog>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoTenantSeed));
        var withBroker = services.GetService<IBrokerConnections>()?.IsConfigured(BrokerConnection) == true;
        var withScreening = services.GetService<MyWealthV2.Application.DueDiligence.IScreeningConnections>()
            ?.IsConfigured(ScreeningConnection) == true;
        var withIdentityChecks = services.GetService<MyWealthV2.Application.DueDiligence.IIdentityCheckConnections>()
            ?.IsConfigured(IdentityCheckConnection) == true;
        var latestTaxYear = InstrumentTaxYears.Latest(services.GetService<TimeProvider>() ?? TimeProvider.System);

        Summary summary = default;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();
            summary = await SeedAsync(db, currencies, withBroker, withScreening, withIdentityChecks, latestTaxYear, logger, token);
        }, cancellationToken);

        logger.LogInformation(
            "Demo seed: tenant {TenantCode} {TenantOutcome}; instruments {InstrumentsCreated} created, {InstrumentsExisting} existing; instruments classified {InstrumentsClassified}, tax year 2026 added {InstrumentsTaxYear2026Added}, already classified {InstrumentsAlreadyClassified}; instruments categorised {InstrumentsCategorised}, already categorised {InstrumentsAlreadyCategorised}; reports {ReportsGranted} granted, {ReportsExisting} existing; firm details {FirmDetailsOutcome}",
            DemoCatalog.TenantCode,
            summary.TenantCreated ? "created" : "existing",
            summary.InstrumentsCreated,
            summary.InstrumentsExisting,
            summary.InstrumentsClassified,
            summary.InstrumentsTaxYear2026Added,
            summary.InstrumentsAlreadyClassified,
            summary.InstrumentsCategorised,
            DemoCatalog.Instruments.Count - summary.InstrumentsCategorised,
            summary.ReportsGranted,
            summary.ReportsExisting,
            summary.FirmDetailsSet ? "set" : "kept");
    }

    private static async Task<Summary> SeedAsync(
        ApplicationDbContext db,
        ICurrencyCatalog currencies,
        bool withBroker,
        bool withScreening,
        bool withIdentityChecks,
        int latestTaxYear,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(
            row => row.Code == DemoCatalog.TenantCode, cancellationToken);
        var tenantCreated = tenant is null;
        if (tenant is null)
        {
            tenant = Tenant.Create(DemoCatalog.TenantName, DemoCatalog.TenantCode, Require(currencies, ReportingCurrency));
            tenant.CreatedBy = CreatedBy;
            // Orders §9.1: only the tenant this run creates; an existing tenant is left alone.
            if (withBroker)
            {
                tenant.SetBrokerConnection(BrokerConnection);
            }

            // Due-diligence-screening §9.1: as the broker connection, with "approval waits" and 30 days.
            if (withScreening)
            {
                tenant.SetScreening(MyWealthV2.Domain.DueDiligence.ScreeningSettings.Create(ScreeningConnection, true, 30));
            }

            // Due-diligence-identity-checks §9.1: as the screening connection.
            if (withIdentityChecks)
            {
                tenant.SetIdentityCheckConnection(IdentityCheckConnection);
            }

            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (!tenant.IsActive)
        {
            logger.LogWarning("Demo seed: tenant {TenantCode} exists and is disabled.", DemoCatalog.TenantCode);
        }

        var existing = (await db.Instruments
                .Include(row => row.FifTreatments)
                .Include(row => row.AssetCategories)
                .Where(row => row.TenantId == tenant.Id)
                .ToListAsync(cancellationToken))
            .ToDictionary(row => row.Symbol, StringComparer.OrdinalIgnoreCase);
        var instrumentsCreated = 0;
        var instrumentsClassified = 0;
        var instrumentsTaxYear2026Added = 0;
        var instrumentsCategorised = 0;
        foreach (var item in DemoCatalog.Instruments)
        {
            if (!existing.TryGetValue(item.Symbol, out var instrument))
            {
                instrument = Instrument.Create(tenant.Id, item.Symbol, item.Name, Require(currencies, item.QuoteCurrency));
                instrument.CreatedBy = CreatedBy;
                db.Instruments.Add(instrument);
                instrumentsCreated++;
            }

            // Instrument-tax-attributes R24, demo-catalog-tax-years R4 to R6, R11.
            switch (DemoCatalog.Classify(
                        instrument, item.IssuerCountry, item.Treatment, item.FirstYearNote, item.Note, latestTaxYear, CreatedBy))
            {
                case DemoClassification.Classified:
                    instrumentsClassified++;
                    break;
                case DemoClassification.TaxYear2026Added:
                    instrumentsTaxYear2026Added++;
                    break;
            }

            // Portfolio-purpose R31.
            if (DemoCatalog.Categorise(instrument, item.Category, CreatedBy))
            {
                instrumentsCategorised++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var reports = await db.Reports
            .Where(row => DemoCatalog.ReportCodes.Contains(row.Code))
            .ToListAsync(cancellationToken);
        var granted = await db.TenantReports
            .Where(row => row.TenantId == tenant.Id)
            .Select(row => row.ReportId)
            .ToListAsync(cancellationToken);
        var reportsGranted = 0;
        var reportsExisting = 0;
        foreach (var code in DemoCatalog.ReportCodes)
        {
            var report = reports.SingleOrDefault(row => row.Code == code)
                         ?? throw new InvalidOperationException(
                             $"Demo seed: report '{code}' is not in the report catalog.");
            if (granted.Contains(report.Id))
            {
                reportsExisting++;
                continue;
            }

            if (!report.IsActive)
            {
                logger.LogWarning("Demo seed: report {ReportCode} is inactive and is not granted.", code);
                continue;
            }

            db.TenantReports.Add(TenantReport.Grant(tenant.Id, report.Id));
            reportsGranted++;
        }

        var firmDetailsSet = DemoCatalog.EnsureFirmDetails(tenant);
        await db.SaveChangesAsync(cancellationToken);

        return new Summary(
            tenantCreated,
            instrumentsCreated,
            DemoCatalog.Instruments.Count - instrumentsCreated,
            instrumentsClassified,
            instrumentsTaxYear2026Added,
            DemoCatalog.Instruments.Count - instrumentsClassified - instrumentsTaxYear2026Added,
            instrumentsCategorised,
            reportsGranted,
            reportsExisting,
            firmDetailsSet);
    }

    private static Currency Require(ICurrencyCatalog currencies, string code) =>
        currencies.TryGet(code)
        ?? throw new InvalidOperationException($"Demo seed: currency '{code}' is not in the currency catalog.");

    private readonly record struct Summary(
        bool TenantCreated,
        int InstrumentsCreated,
        int InstrumentsExisting,
        int InstrumentsClassified,
        int InstrumentsTaxYear2026Added,
        int InstrumentsAlreadyClassified,
        int InstrumentsCategorised,
        int ReportsGranted,
        int ReportsExisting,
        bool FirmDetailsSet);
}
