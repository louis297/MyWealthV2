using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

[Parallelizable]
public class TestSeedInstrumentsTests
{
    /// <summary>Valuation run §9.1: the weekdays from 2026-01-02 to 2026-03-31, one history row each.</summary>
    private static readonly int HistoryWeekdays = Enumerable.Range(0, 89)
        .Select(offset => new DateOnly(2026, 1, 2).AddDays(offset))
        .Count(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday);

    private static readonly (string Symbol, string Name, string Quote, bool Active, decimal? Price)[] Catalog =
    [
        ("6758", "Sony Group", "JPY", true, 13000m),
        ("7203", "Toyota Motor", "JPY", true, 3000m),
        ("9984", "SoftBank Group", "JPY", true, 8000m),
        ("AAPL", "Apple Inc.", "USD", true, 180m),
        ("ACME.SIM", "Acme Simulated Holdings", "USD", true, 100m),
        ("AIA", "Auckland International Airport", "NZD", true, 8.50m),
        ("AIR", "Airbus SE", "EUR", true, 150m),
        ("BHP", "BHP Group", "AUD", true, 45m),
        ("CBA", "Commonwealth Bank of Australia", "AUD", true, 130m),
        ("FPH", "Fisher & Paykel Healthcare", "NZD", true, 30m),
        ("HSBA", "HSBC Holdings", "GBP", true, 7m),
        ("KIWI.SIM", "Kiwi Simulated Fund", "NZD", true, 5m),
        ("MEL", "Meridian Energy", "NZD", true, 5.50m),
        ("MSFT", "Microsoft Corporation", "USD", true, 400m),
        ("NZD-CASH", "Demo disabled cash proxy", "NZD", false, null),
        ("OR", "L'Oréal", "EUR", true, 400m),
        ("SAP", "SAP SE", "EUR", true, 180m),
        ("SHEL", "Shell plc", "GBP", true, 28m),
        ("ULVR", "Unilever", "GBP", true, 45m),
        ("VTI", "Vanguard Total Stock Market ETF", "USD", true, 250m),
        ("WOW", "Woolworths Group", "AUD", true, 35m)
    ];

    [Test]
    public async Task Seed_IsIdempotentAndSeedsPrices()
    {
        await using var db = OpenDb();
        await EnsureDemoTenantAsync(db);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await LoadSeededAsync(db);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await LoadSeededAsync(db);

        first.Select(row => row.Symbol).ShouldBe(Catalog.Select(row => row.Symbol));
        second.Select(row => row.PublicId).ShouldBe(first.Select(row => row.PublicId));

        foreach (var expected in Catalog)
        {
            var instrument = first.Single(row => row.Symbol == expected.Symbol);
            instrument.Name.ShouldBe(expected.Name);
            instrument.QuoteCurrency.ShouldBe(expected.Quote);
            instrument.IsActive.ShouldBe(expected.Active);
        }

        var ids = first.Select(instrument => instrument.Id).ToList();
        var stored = await db.InstrumentPrices.AsNoTracking()
            .Where(row => ids.Contains(row.InstrumentId))
            .ToListAsync();
        var asOf = new DateOnly(2026, 1, 1);
        foreach (var expected in Catalog)
        {
            var instrument = first.Single(row => row.Symbol == expected.Symbol);
            var price = stored.SingleOrDefault(row => row.InstrumentId == instrument.Id && row.AsOfDate == asOf);
            if (expected.Price is null)
            {
                price.ShouldBeNull();
                continue;
            }

            price.ShouldNotBeNull();
            price.Price.ShouldBe(expected.Price.Value);
            // Simulated instruments §9.1: a .SIM row is the simulator's price.
            price.Source.ShouldBe(expected.Symbol.EndsWith(".SIM", StringComparison.Ordinal) ? "Simulator" : "EODHD");
        }

        (await db.InstrumentPrices.AsNoTracking().CountAsync(row => ids.Contains(row.InstrumentId)))
            .ShouldBe(Catalog.Count(row => row.Price is not null)
                      + Catalog.Count(row => row.Price is not null && !row.Symbol.EndsWith(".SIM", StringComparison.Ordinal)) * HistoryWeekdays);
    }

    // Instrument-tax-attributes R25, demo-catalog-tax-years R1, R2, §5.1: the demo catalog, ACME.SIM and KIWI.SIM for tax
    // years 2026 and 2027 in demo and demo2; NZD-CASH not classified.
    [TestCase(DevelopmentIdentitySeeder.DemoTenantCode, DevelopmentIdentitySeeder.DemoTenantName)]
    [TestCase(DevelopmentIdentitySeeder.SecondTenantCode, DevelopmentIdentitySeeder.SecondTenantName)]
    public async Task Seed_ClassifiesTheCatalogAndTheSimulatedInstruments(string code, string name)
    {
        await using var db = OpenDb();
        await EnsureTenantAsync(db, code, name);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await LoadTaxAttributesAsync(db, code);
        var firstRows = await RowIdsAsync(db, code);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        (await LoadTaxAttributesAsync(db, code)).ShouldBe(first);
        (await RowIdsAsync(db, code)).ShouldBe(firstRows);
        first.Count.ShouldBe(Catalog.Length);
        first["VTI"].ShouldBe("US|2026 Attributing ,2027 Attributing ");
        first["AIA"].ShouldBe("NZ|2026 NotForeign ,2027 NotForeign ");
        first["BHP"].ShouldBe("AU|2026 ExemptAsxListed Checked on 2026-11-27 in Inland Revenue's FIF Australian listed share exemption tool: exempt for 1 April 2025 to 31 March 2026.,2027 ExemptAsxListed Assumed from tax year 2026: on 2026-11-27 Inland Revenue's FIF Australian listed share exemption tool showed the exemption for 1 April 2025 to 31 March 2026 only.");
        first["AIR"].ShouldBe("NL|2026 Attributing ,2027 Attributing ");
        first["ACME.SIM"].ShouldBe("US|2026 Attributing ,2027 Attributing ");
        first["KIWI.SIM"].ShouldBe("NZ|2026 NotForeign ,2027 NotForeign ");
        first["NZD-CASH"].ShouldBe("|");
        first.Count(pair => pair.Value != "|").ShouldBe(Catalog.Length - 1);
    }

    // Demo-catalog-tax-years R5, R7, R10: on a database TestSeed seeded before the slice, the next start adds the rows of
    // tax year 2026 and keeps the rows of 2027; the start after it changes nothing.
    [Test]
    public async Task Seed_OnADatabaseSeededBeforeTheTaxYear2026Rows_AddsThem()
    {
        const string code = DevelopmentIdentitySeeder.DemoTenantCode;
        Dictionary<string, string> expected;
        await using (var db = OpenDb())
        {
            await EnsureDemoTenantAsync(db);
            await TestSeed.SeedAsync(db, CancellationToken.None);
            expected = await LoadTaxAttributesAsync(db, code);
            var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == code);
            await db.InstrumentFifTreatments.Where(row => row.TenantId == tenant.Id && row.TaxYear == 2026).ExecuteDeleteAsync();
        }

        List<int> rowsOf2027;
        await using (var db = OpenDb())
        {
            (await LoadTaxAttributesAsync(db, code))["VTI"].ShouldBe("US|2027 Attributing ");
            rowsOf2027 = await RowIdsAsync(db, code);
            await TestSeed.SeedAsync(db, CancellationToken.None);
        }

        List<int> rows;
        await using (var db = OpenDb())
        {
            (await LoadTaxAttributesAsync(db, code)).ShouldBe(expected);
            rows = await RowIdsAsync(db, code);
            rowsOf2027.ShouldBeSubsetOf(rows);
            rows.Count.ShouldBe(rowsOf2027.Count * 2);
            await TestSeed.SeedAsync(db, CancellationToken.None);
        }

        await using (var db = OpenDb())
        {
            (await RowIdsAsync(db, code)).ShouldBe(rows);
            (await LoadTaxAttributesAsync(db, code)).ShouldBe(expected);
        }
    }

    // Portfolio-purpose R31, §5.1: the demo catalog, ACME.SIM and KIWI.SIM in demo and demo2; NZD-CASH not categorised.
    [TestCase(DevelopmentIdentitySeeder.DemoTenantCode, DevelopmentIdentitySeeder.DemoTenantName)]
    [TestCase(DevelopmentIdentitySeeder.SecondTenantCode, DevelopmentIdentitySeeder.SecondTenantName)]
    public async Task Seed_CategorisesTheCatalogAndTheSimulatedInstruments(string code, string name)
    {
        await using var db = OpenDb();
        await EnsureTenantAsync(db, code, name);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await LoadCategoriesAsync(code);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        (await LoadCategoriesAsync(code)).ShouldBe(first);
        first.ShouldBe(Catalog.Select(row => row.Symbol).Order(StringComparer.Ordinal).Select(symbol => symbol == "NZD-CASH"
            ? "NZD-CASH|"
            : $"{symbol}|{(Australasian.Contains(symbol) ? "AustralasianEquities" : "InternationalEquities")} 100 system"));
    }

    private static readonly string[] Australasian = ["AIA", "FPH", "MEL", "BHP", "CBA", "WOW", "KIWI.SIM"];

    private static async Task<List<string>> LoadCategoriesAsync(string code)
    {
        await using var db = OpenDb();
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == code);
        var instruments = await db.Instruments.AsNoTracking().Include(row => row.AssetCategories)
            .Where(row => row.TenantId == tenant.Id)
            .ToListAsync();
        return instruments
            .OrderBy(row => row.Symbol, StringComparer.Ordinal)
            .Select(row => $"{row.Symbol}|" + string.Join(",", row.AssetCategories.Select(rows => $"{rows.Category} {rows.Percent} {rows.CreatedBy}")))
            .ToList();
    }

    private static async Task<List<int>> RowIdsAsync(ApplicationDbContext db, string code)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == code);
        return await db.InstrumentFifTreatments.AsNoTracking()
            .Where(row => row.TenantId == tenant.Id)
            .OrderBy(row => row.Id)
            .Select(row => row.Id)
            .ToListAsync();
    }

    private static async Task<Dictionary<string, string>> LoadTaxAttributesAsync(ApplicationDbContext db, string code)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == code);
        var instruments = await db.Instruments.AsNoTracking().Include(row => row.FifTreatments)
            .Where(row => row.TenantId == tenant.Id)
            .ToListAsync();
        return instruments.ToDictionary(
            row => row.Symbol,
            row => $"{row.IssuerCountry}|" + string.Join(",", row.FifTreatments
                .OrderBy(fif => fif.TaxYear)
                .Select(fif => $"{fif.TaxYear} {fif.Treatment} {fif.Note}")));
    }

    private static Task EnsureDemoTenantAsync(ApplicationDbContext db) =>
        EnsureTenantAsync(db, DevelopmentIdentitySeeder.DemoTenantCode, DevelopmentIdentitySeeder.DemoTenantName);

    private static async Task EnsureTenantAsync(ApplicationDbContext db, string code, string name)
    {
        if (await db.Tenants.AnyAsync(row => row.Code == code))
        {
            return;
        }

        db.Tenants.Add(Tenant.Create(name, code, Currency.Create("NZD", "New Zealand Dollar", 2)));
        await db.SaveChangesAsync();
    }

    private static async Task<List<Instrument>> LoadSeededAsync(ApplicationDbContext db)
    {
        var tenant = await db.Tenants.SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);
        return await db.Instruments.AsNoTracking()
            .Where(row => row.TenantId == tenant.Id)
            .OrderBy(row => row.Symbol)
            .ToListAsync();
    }

    private static ApplicationDbContext OpenDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(SchemaDatabaseSetup.ConnectionString)
            .Options;
        return new ApplicationDbContext(options);
    }
}
