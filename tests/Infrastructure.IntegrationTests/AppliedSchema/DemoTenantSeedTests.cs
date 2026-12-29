using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Broker;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Broker;
using MyWealthV2.Infrastructure.Currencies;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Interceptors;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

// demo-tenant-seed R4–R12. Each test owns a scratch database with every schema script applied,
// so the demo tenant does not exist until the test creates it.
[Parallelizable]
public class DemoTenantSeedTests
{
    private ScratchSchemaDatabase _database = null!;
    private CapturingLoggerProvider _logs = null!;

    [SetUp]
    public async Task CreateDatabase()
    {
        _logs = new CapturingLoggerProvider();
        _database = await ScratchSchemaDatabase.CreateAsync("demo_seed");
        await _database.ApplyAllAsync();
    }

    [TearDown]
    public async Task DropDatabase()
    {
        _logs.Dispose();
        await _database.DisposeAsync();
    }

    [Test]
    public async Task EmptyDatabase_CreatesTheTenantTheCatalogAndTwentyOneGrants()
    {
        await using var provider = BuildProvider();

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = (await db.Tenants.AsNoTracking().ToListAsync()).ShouldHaveSingleItem();
        tenant.Code.ShouldBe("demo");
        tenant.Name.ShouldBe("Demo Advisory");
        tenant.ReportingCurrency.ShouldBe("USD");
        tenant.IsActive.ShouldBeTrue();
        tenant.CreatedBy.ShouldBe("system");
        tenant.AllowedCustodyModes.ShouldBe([CustodyMode.External, CustodyMode.Custodial]);
        tenant.FirmDetails.ShouldBe(DemoFirmDetails);

        var instruments = await db.Instruments.AsNoTracking()
            .Where(row => row.TenantId == tenant.Id)
            .ToListAsync();
        instruments.Select(row => (row.Symbol, row.Name, row.QuoteCurrency, row.IsActive))
            .OrderBy(row => row.Symbol, StringComparer.Ordinal)
            .ShouldBe(ExpectedCatalog.Select(row => (row.Symbol, row.Name, row.Quote, true))
                .OrderBy(row => row.Symbol, StringComparer.Ordinal));
        instruments.ShouldAllBe(row => row.CreatedBy == "system");

        (await GrantedCodesAsync(db, tenant.Id)).ShouldBe(["adviser-balances", "bank-reconciliation", "custodian-reconciliation", "customer-advice-document", "customer-fif", "customer-fund-exit-notice", "customer-fund-tax-statement", "customer-income-summary", "customer-performance", "customer-pricing-error-notice", "customer-statement", "customer-trade-confirmation", "customer-transactions", "customer-unit-confirmation", "due-diligence-register", "fee-income", "funds-under-management", "fund-tax-return-report", "fund-update", "limit-breach-report", "pricing-error-report"]);
    }

    // Demo-catalog-tax-years R1, R2, R4, §5.1: each instrument of the demo catalog is classified for tax years 2026
    // and 2027, with the same treatment; only the three ASX instruments have notes.
    [Test]
    public async Task EmptyDatabase_ClassifiesTheCatalogForTaxYears2026And2027()
    {
        await using var provider = BuildProvider();

        await RunAsync(provider);

        (await TaxAttributesAsync(provider, "demo")).ShouldBe(ExpectedTaxAttributes
            .OrderBy(row => row.Symbol, StringComparer.Ordinal)
            .Select(row => $"{row.Symbol}|{row.Country}|2026 {row.Treatment} {row.CheckedNote},2027 {row.Treatment} {row.Note}|system"));
    }

    // Demo-catalog-tax-years R4, R6: an existing instrument with no tax attribute is classified; one with a country only,
    // or with a row a person wrote, is left unchanged.
    [Test]
    public async Task ExistingDemoInstruments_WithNoTaxAttribute_AreClassified_AndAPersonsStatementIsLeftUnchanged()
    {
        await _database.ExecuteAsync("""
            INSERT INTO [Tenants] ([PublicId], [Name], [Code], [Created], [LastModified], [ReportingCurrency], [IsActive], [AllowsExternalAccounts], [AllowsCustodialAccounts])
            VALUES (NEWID(), N'Demo Advisory', N'demo', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), 'USD', 1, 1, 1);
            DECLARE @t int = SCOPE_IDENTITY();
            INSERT INTO [Instruments] ([PublicId], [TenantId], [Symbol], [Name], [QuoteCurrency], [IsActive], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @t, N'VTI', N'Vanguard Total Stock Market ETF', 'USD', 1, SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            INSERT INTO [Instruments] ([PublicId], [TenantId], [Symbol], [Name], [QuoteCurrency], [IsActive], [IssuerCountry], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @t, N'AAPL', N'Apple Inc.', 'USD', 1, 'GB', SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            INSERT INTO [Instruments] ([PublicId], [TenantId], [Symbol], [Name], [QuoteCurrency], [IsActive], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @t, N'MSFT', N'Microsoft Corporation', 'USD', 1, SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            INSERT INTO [InstrumentFifTreatments] ([TenantId], [InstrumentId], [TaxYear], [Treatment], [Note], [Created], [CreatedBy], [LastModified])
            VALUES (@t, SCOPE_IDENTITY(), 2026, 5, N'by hand', SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            """);
        await using var provider = BuildProvider();

        await RunAsync(provider);

        var attributes = await TaxAttributesAsync(provider, "demo");
        attributes.ShouldContain("VTI|US|2026 Attributing ,2027 Attributing |system");
        attributes.ShouldContain("AAPL|GB||");
        attributes.ShouldContain("MSFT||2026 AttributingNoFdr by hand|someone");
        attributes.Count(row => row.EndsWith("|system", StringComparison.Ordinal)).ShouldBe(16);
        _logs.Entries.ShouldContain(entry => entry.Level == LogLevel.Information
            && entry.Message.Contains("instruments 15 created, 3 existing; instruments classified 16, tax year 2026 added 0, already classified 2; instruments categorised 18, already categorised 0;"));
    }

    // Demo-catalog-tax-years R5, R6, R11: a demo tenant classified by the seed of before the slice gets the row of tax
    // year 2026 on every instrument, with the row of 2027 kept as it was. An instrument a person changed, or one with a
    // row of 2026 written by hand, is left unchanged, and so is another tenant's instrument of the same symbol.
    [Test]
    public async Task DemoTenantClassifiedByTheEarlierSeed_GetsTheRowOf2026_AndAPersonsStatementIsLeftUnchanged()
    {
        await using var provider = BuildProvider();
        await RunAsync(provider);
        // As the seed of before the slice wrote it: the country and one row, for tax year 2027, with its note.
        // AAPL keeps a row of 2026 that a person added by hand; MEL was changed by a person.
        await _database.ExecuteAsync("""
            DECLARE @aapl int = (SELECT [Id] FROM [Instruments] WHERE [Symbol] = N'AAPL');
            DECLARE @mel int = (SELECT [Id] FROM [Instruments] WHERE [Symbol] = N'MEL');
            DELETE FROM [InstrumentFifTreatments] WHERE [TaxYear] = 2026 AND [InstrumentId] <> @aapl;
            UPDATE [InstrumentFifTreatments] SET [Note] = N'by hand', [CreatedBy] = N'someone' WHERE [InstrumentId] = @aapl AND [TaxYear] = 2026;
            UPDATE [Instruments] SET [IssuerCountry] = 'AU' WHERE [Id] = @mel;
            UPDATE [InstrumentFifTreatments] SET [Treatment] = 4, [CreatedBy] = N'someone' WHERE [InstrumentId] = @mel;
            """);
        await _database.ExecuteAsync("""
            INSERT INTO [Tenants] ([PublicId], [Name], [Code], [Created], [LastModified], [ReportingCurrency], [IsActive], [AllowsExternalAccounts], [AllowsCustodialAccounts])
            VALUES (NEWID(), N'Other', N'other', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), 'USD', 1, 1, 1);
            DECLARE @t int = SCOPE_IDENTITY();
            INSERT INTO [Instruments] ([PublicId], [TenantId], [Symbol], [Name], [QuoteCurrency], [IsActive], [IssuerCountry], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @t, N'VTI', N'Vanguard Total Stock Market ETF', 'USD', 1, 'US', SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            INSERT INTO [InstrumentFifTreatments] ([TenantId], [InstrumentId], [TaxYear], [Treatment], [Note], [Created], [CreatedBy], [LastModified])
            VALUES (@t, SCOPE_IDENTITY(), 2027, 4, NULL, SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            """);
        var rowsOf2027 = await RowsOf2027Async();

        await RunAsync(provider);

        var attributes = await TaxAttributesAsync(provider, "demo");
        attributes.ShouldContain("AAPL|US|2026 Attributing by hand,2027 Attributing |someone,system");
        attributes.ShouldContain("MEL|AU|2027 Attributing |someone");
        attributes.ShouldContain("VTI|US|2026 Attributing ,2027 Attributing |system");
        attributes.ShouldContain($"BHP|AU|2026 ExemptAsxListed {AsxCheckedNote},2027 ExemptAsxListed {AsxNote}|system");
        attributes.Where(row => !row.StartsWith("AAPL|", StringComparison.Ordinal) && !row.StartsWith("MEL|", StringComparison.Ordinal))
            .ShouldBe(ExpectedTaxAttributes
                .Where(row => row.Symbol is not "AAPL" and not "MEL")
                .OrderBy(row => row.Symbol, StringComparer.Ordinal)
                .Select(row => $"{row.Symbol}|{row.Country}|2026 {row.Treatment} {row.CheckedNote},2027 {row.Treatment} {row.Note}|system"));
        (await RowsOf2027Async()).ShouldBe(rowsOf2027);
        (await TaxAttributesAsync(provider, "other")).ShouldBe(["VTI|US|2027 Attributing |someone"]);
        _logs.Entries.ShouldContain(entry => entry.Level == LogLevel.Information
            && entry.Message == "Demo seed: tenant demo existing; instruments 0 created, 18 existing; instruments classified 0, tax year 2026 added 16, already classified 2; instruments categorised 0, already categorised 18; reports 0 granted, 21 existing; firm details kept");
    }

    // Demo-catalog-tax-years R5, R7, R11: the whole demo tenant as the earlier seed wrote it, then a second run.
    [Test]
    public async Task DemoTenantClassifiedByTheEarlierSeed_GetsEighteenRows_AndASecondRunWritesNone()
    {
        await using var provider = BuildProvider();
        await RunAsync(provider);
        await _database.ExecuteAsync("DELETE FROM [InstrumentFifTreatments] WHERE [TaxYear] = 2026;");
        var rowsOf2027 = await RowsOf2027Async();

        await RunAsync(provider);
        var afterFirst = await SnapshotAsync(provider);
        await RunAsync(provider);

        (await SnapshotAsync(provider)).ShouldBe(afterFirst);
        (await RowsOf2027Async()).ShouldBe(rowsOf2027);
        (await TaxAttributesAsync(provider, "demo")).ShouldBe(ExpectedTaxAttributes
            .OrderBy(row => row.Symbol, StringComparer.Ordinal)
            .Select(row => $"{row.Symbol}|{row.Country}|2026 {row.Treatment} {row.CheckedNote},2027 {row.Treatment} {row.Note}|system"));
        var summaries = _logs.Entries
            .Where(entry => entry.Level == LogLevel.Information && entry.Message.StartsWith("Demo seed:"))
            .Select(entry => entry.Message)
            .ToList();
        summaries.Count.ShouldBe(3);
        summaries[1].ShouldBe(
            "Demo seed: tenant demo existing; instruments 0 created, 18 existing; instruments classified 0, tax year 2026 added 18, already classified 0; instruments categorised 0, already categorised 18; reports 0 granted, 21 existing; firm details kept");
        summaries[2].ShouldBe(
            "Demo seed: tenant demo existing; instruments 0 created, 18 existing; instruments classified 0, tax year 2026 added 0, already classified 18; instruments categorised 0, already categorised 18; reports 0 granted, 21 existing; firm details kept");
    }

    // Orders §9.1: the demo tenant this run creates gets the broker connection `simulator` when the host has it.
    [Test]
    public async Task WithTheSimulatorBrokerConnectionConfigured_TheTenantItCreatesGetsIt()
    {
        await using var provider = BuildProvider(withBroker: true);

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync()).BrokerConnection.ShouldBe("simulator");
    }

    [Test]
    public async Task WithoutTheBrokerConnection_TheTenantGetsNone_AndALaterRunLeavesTheExistingTenantAlone()
    {
        await using (var bare = BuildProvider())
        {
            await RunAsync(bare);
        }

        await using var provider = BuildProvider(withBroker: true);
        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync()).BrokerConnection.ShouldBeNull();
    }

    // Due-diligence-screening §9.1: the demo tenant this run creates gets the screening connection `simulator` when the
    // host has it, with "approval waits" and 30 days.
    [Test]
    public async Task WithTheSimulatorScreeningConnectionConfigured_TheTenantItCreatesGetsIt()
    {
        await using var provider = BuildProvider(withScreening: true);

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync()).Screening
            .ShouldBe(new MyWealthV2.Domain.DueDiligence.ScreeningSettings("simulator", true, 30));
    }

    [Test]
    public async Task WithoutTheScreeningConnection_TheTenantGetsNone()
    {
        await using var provider = BuildProvider();

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync()).ScreeningConnection.ShouldBeNull();
    }

    // Due-diligence-identity-checks §9.1: the demo tenant this run creates gets the identity check connection
    // `simulator` when the host has it.
    [Test]
    public async Task WithTheSimulatorIdentityCheckConnectionConfigured_TheTenantItCreatesGetsIt()
    {
        await using var provider = BuildProvider(withIdentityChecks: true);

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync()).IdentityCheckConnection.ShouldBe("simulator");
    }

    [Test]
    public async Task WithoutTheIdentityCheckConnection_TheTenantGetsNone()
    {
        await using var provider = BuildProvider();

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync()).IdentityCheckConnection.ShouldBeNull();
    }

    [Test]
    public async Task SecondRun_CreatesNoRowsAndChangesNothing()
    {
        await using var provider = BuildProvider();
        await RunAsync(provider);
        var before = await SnapshotAsync(provider);
        before.ShouldContain("|demo|");
        before.ShouldContain("|2027|ExemptAsxListed|");

        await RunAsync(provider);

        (await SnapshotAsync(provider)).ShouldBe(before);
    }

    [Test]
    public async Task ExistingDemoTenant_KeepsItsRowsAndAddsWhatIsMissing()
    {
        await _database.ExecuteAsync("""
            INSERT INTO [Tenants] ([PublicId], [Name], [Code], [Created], [LastModified], [ReportingCurrency], [IsActive], [AllowsExternalAccounts], [AllowsCustodialAccounts])
            VALUES (NEWID(), N'Renamed Demo', N'demo', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), 'NZD', 0, 1, 0);
            DECLARE @t int = SCOPE_IDENTITY();
            INSERT INTO [Instruments] ([PublicId], [TenantId], [Symbol], [Name], [QuoteCurrency], [IsActive], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), @t, N'VTI', N'Edited name', 'USD', 0, SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            INSERT INTO [TenantReports] ([TenantId], [ReportId])
            SELECT @t, [Id] FROM [Reports] WHERE [Code] = N'customer-transactions';
            """);
        await using var provider = BuildProvider();

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.AsNoTracking().SingleAsync();
        tenant.Name.ShouldBe("Renamed Demo");
        tenant.ReportingCurrency.ShouldBe("NZD");
        tenant.IsActive.ShouldBeFalse();
        tenant.AllowedCustodyModes.ShouldBe([CustodyMode.External]);

        var vti = await db.Instruments.AsNoTracking().SingleAsync(row => row.Symbol == "VTI");
        vti.Name.ShouldBe("Edited name");
        vti.IsActive.ShouldBeFalse();
        vti.CreatedBy.ShouldBe("someone");
        (await db.Instruments.CountAsync(row => row.TenantId == tenant.Id)).ShouldBe(ExpectedCatalog.Length);

        (await GrantedCodesAsync(db, tenant.Id)).ShouldBe(["adviser-balances", "bank-reconciliation", "custodian-reconciliation", "customer-advice-document", "customer-fif", "customer-fund-exit-notice", "customer-fund-tax-statement", "customer-income-summary", "customer-performance", "customer-pricing-error-notice", "customer-statement", "customer-trade-confirmation", "customer-transactions", "customer-unit-confirmation", "due-diligence-register", "fee-income", "funds-under-management", "fund-tax-return-report", "fund-update", "limit-breach-report", "pricing-error-report"]);
        _logs.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("disabled"));
    }

    // Income-summary R36, performance-report R39: a demo tenant that lacks one grant gets it and keeps the others.
    // Customer-statement R37: firm details a person has set are left as they are.
    [Test]
    public async Task DemoTenantWithFirmDetailsSetByAPerson_KeepsThem()
    {
        await using var provider = BuildProvider();
        await RunAsync(provider);
        await _database.ExecuteAsync("UPDATE [Tenants] SET [FirmAddress] = NULL, [FirmContact] = NULL, [FirmNote] = NULL, [FirmName] = N'Set by hand' WHERE [Code] = N'demo';");

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == "demo")).FirmDetails
            .ShouldBe(new FirmDetails("Set by hand", null, null, null));
    }

    // Customer-statement R37: a demo tenant with no firm detail gets the demo firm's.
    [Test]
    public async Task DemoTenantWithNoFirmDetails_GetsThoseOfTheDemoFirm()
    {
        await using var provider = BuildProvider();
        await RunAsync(provider);
        await _database.ExecuteAsync("UPDATE [Tenants] SET [FirmName] = NULL, [FirmAddress] = NULL, [FirmContact] = NULL, [FirmNote] = NULL WHERE [Code] = N'demo';");

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == "demo")).FirmDetails.ShouldBe(DemoFirmDetails);
        _logs.Entries.Last(entry => entry.Message.StartsWith("Demo seed: tenant")).Message.ShouldEndWith("; firm details set");
    }

    [Test]
    public async Task DemoTenantWithoutOneGrant_GetsItAndKeepsTheOthers()
    {
        await using var provider = BuildProvider();
        await RunAsync(provider);
        await _database.ExecuteAsync("""
            DELETE FROM [TenantReports]
            WHERE [ReportId] = (SELECT [Id] FROM [Reports] WHERE [Code] = N'customer-income-summary');
            """);
        var before = await GrantIdsAsync(provider);

        await RunAsync(provider);

        var after = await GrantIdsAsync(provider);
        after.Keys.ShouldBe(["adviser-balances", "bank-reconciliation", "custodian-reconciliation", "customer-advice-document", "customer-fif", "customer-fund-exit-notice", "customer-fund-tax-statement", "customer-income-summary", "customer-performance", "customer-pricing-error-notice", "customer-statement", "customer-trade-confirmation", "customer-transactions", "customer-unit-confirmation", "due-diligence-register", "fee-income", "fund-tax-return-report", "fund-update", "funds-under-management", "limit-breach-report", "pricing-error-report"]);
        foreach (var (code, id) in before)
            after[code].ShouldBe(id);
        before.Keys.ShouldNotContain("customer-income-summary");
        _logs.Entries.ShouldContain(entry =>
            entry.Level == LogLevel.Information && entry.Message.EndsWith("reports 1 granted, 20 existing; firm details kept"));
    }

    [Test]
    public async Task InactiveCatalogReport_IsNotGrantedAndIsLogged()
    {
        await _database.ExecuteAsync("UPDATE [Reports] SET [IsActive] = 0 WHERE [Code] = N'adviser-balances'");
        await using var provider = BuildProvider();

        await RunAsync(provider);

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = (await db.Tenants.AsNoTracking().Where(row => row.Code == "demo").ToListAsync())
            .ShouldHaveSingleItem();
        (await GrantedCodesAsync(db, tenant.Id)).ShouldBe(["bank-reconciliation", "custodian-reconciliation", "customer-advice-document", "customer-fif", "customer-fund-exit-notice", "customer-fund-tax-statement", "customer-income-summary", "customer-performance", "customer-pricing-error-notice", "customer-statement", "customer-trade-confirmation", "customer-transactions", "customer-unit-confirmation", "due-diligence-register", "fee-income", "funds-under-management", "fund-tax-return-report", "fund-update", "limit-breach-report", "pricing-error-report"]);
        _logs.Entries.ShouldContain(entry =>
            entry.Level == LogLevel.Warning && entry.Message.Contains("adviser-balances"));
    }

    // Portfolio-purpose R31, §5.1: one row of 100 for each instrument of the demo catalog.
    [Test]
    public async Task EmptyDatabase_CategorisesTheCatalog_AndASecondRunChangesNothing()
    {
        await using var provider = BuildProvider();

        await RunAsync(provider);

        var rows = await CategoriesAsync("demo");
        rows.ShouldBe(ExpectedCatalog.Select(row => row.Symbol).Order(StringComparer.Ordinal)
            .Select(symbol => $"{symbol}|{(Australasian.Contains(symbol) ? 4 : 5)} 100|system"));
        await RunAsync(provider);
        (await CategoriesAsync("demo")).ShouldBe(rows);
    }

    // Portfolio-purpose R31: an existing demo instrument that is not categorised gets its row, one that a person
    // categorised is left unchanged, and another tenant's instrument of the same symbol is not touched.
    [Test]
    public async Task ExistingDemoInstruments_NotCategorised_GetTheirRow_AndAPersonsStatementIsLeftUnchanged()
    {
        await using var provider = BuildProvider();
        await RunAsync(provider);
        await _database.ExecuteAsync("""
            DELETE FROM [InstrumentAssetCategories];
            INSERT INTO [InstrumentAssetCategories] ([TenantId], [InstrumentId], [Category], [Percent], [Created], [CreatedBy])
            SELECT [TenantId], [Id], 9, 100, SYSDATETIMEOFFSET(), N'someone' FROM [Instruments] WHERE [Symbol] = N'VTI';
            UPDATE [Instruments] SET [AssetCategoryNote] = N'by hand' WHERE [Symbol] = N'VTI';
            INSERT INTO [Tenants] ([PublicId], [Name], [Code], [Created], [LastModified], [ReportingCurrency], [IsActive], [AllowsExternalAccounts], [AllowsCustodialAccounts])
            VALUES (NEWID(), N'Other', N'other', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), 'USD', 1, 1, 1);
            INSERT INTO [Instruments] ([PublicId], [TenantId], [Symbol], [Name], [QuoteCurrency], [IsActive], [Created], [CreatedBy], [LastModified])
            VALUES (NEWID(), SCOPE_IDENTITY(), N'AAPL', N'Apple Inc.', 'USD', 1, SYSDATETIMEOFFSET(), N'someone', SYSDATETIMEOFFSET());
            """);

        await RunAsync(provider);

        var rows = await CategoriesAsync("demo");
        rows.Count.ShouldBe(18);
        rows.ShouldContain("VTI|9 100|someone");
        rows.ShouldContain("AIA|4 100|system");
        rows.ShouldContain("AAPL|5 100|system");
        (await CategoriesAsync("other")).ShouldBe(["AAPL||"]);
        _logs.Entries.ShouldContain(entry => entry.Level == LogLevel.Information
            && entry.Message.Contains("; instruments categorised 17, already categorised 1;"));
    }

    [Test]
    public async Task OtherTenant_IsUntouchedAndNothingElseIsWritten()
    {
        await _database.ExecuteAsync(ScratchSchemaDatabase.TenantRows("o", "other"));
        var before = await OtherRowCountsAsync();
        await using var provider = BuildProvider();

        await RunAsync(provider);

        (await OtherRowCountsAsync()).ShouldBe(before);
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.Select(row => row.Code).OrderBy(code => code).ToListAsync())
            .ShouldBe(["demo", "other"]);
        var other = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == "other");
        (await db.Instruments.CountAsync(row => row.TenantId == other.Id)).ShouldBe(2);
        (await db.TenantReports.CountAsync(row => row.TenantId == other.Id)).ShouldBe(0);
        (await db.Instruments.CountAsync(row => row.TenantId == other.Id && row.IssuerCountry != null)).ShouldBe(0);
        (await db.InstrumentFifTreatments.CountAsync(row => row.TenantId == other.Id)).ShouldBe(0);
        (await db.InstrumentFifTreatments.CountAsync()).ShouldBe(36);
    }

    [Test]
    public async Task FailureAfterTheTenantInsert_RollsBackTheWholeRun()
    {
        await _database.ExecuteAsync("""
            DELETE FROM [ReportSchedules];
            DELETE FROM [Reports] WHERE [Code] = N'adviser-balances';
            """);
        await using var provider = BuildProvider();

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => RunAsync(provider));

        exception.Message.ShouldContain("adviser-balances");
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.Tenants.AnyAsync()).ShouldBeFalse();
        (await db.Instruments.AnyAsync()).ShouldBeFalse();
        (await db.TenantReports.AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task Run_LogsWhatWasCreatedAndWhatExisted()
    {
        await using var provider = BuildProvider();

        await RunAsync(provider);
        await RunAsync(provider);

        var summaries = _logs.Entries
            .Where(entry => entry.Level == LogLevel.Information && entry.Message.StartsWith("Demo seed:"))
            .Select(entry => entry.Message)
            .ToList();
        summaries.Count.ShouldBe(2);
        summaries[0].ShouldBe(
            "Demo seed: tenant demo created; instruments 18 created, 0 existing; instruments classified 18, tax year 2026 added 0, already classified 0; instruments categorised 18, already categorised 0; reports 21 granted, 0 existing; firm details set");
        summaries[1].ShouldBe(
            "Demo seed: tenant demo existing; instruments 0 created, 18 existing; instruments classified 0, tax year 2026 added 0, already classified 18; instruments categorised 0, already categorised 18; reports 0 granted, 21 existing; firm details kept");
    }

    /// <summary>Customer-statement R37: the firm details the demo seed sets.</summary>
    private static readonly FirmDetails DemoFirmDetails = new(
        null,
        "1 Example Street\nWellington 6011\nNew Zealand",
        "Questions about this document: statements@demo.example",
        "Demo firm. Not a real provider.");

    private static readonly (string Symbol, string Name, string Quote)[] ExpectedCatalog =
    [
        ("VTI", "Vanguard Total Stock Market ETF", "USD"),
        ("AAPL", "Apple Inc.", "USD"),
        ("MSFT", "Microsoft Corporation", "USD"),
        ("AIA", "Auckland International Airport", "NZD"),
        ("FPH", "Fisher & Paykel Healthcare", "NZD"),
        ("MEL", "Meridian Energy", "NZD"),
        ("BHP", "BHP Group", "AUD"),
        ("CBA", "Commonwealth Bank of Australia", "AUD"),
        ("WOW", "Woolworths Group", "AUD"),
        ("SAP", "SAP SE", "EUR"),
        ("AIR", "Airbus SE", "EUR"),
        ("OR", "L'Oréal", "EUR"),
        ("SHEL", "Shell plc", "GBP"),
        ("HSBA", "HSBC Holdings", "GBP"),
        ("ULVR", "Unilever", "GBP"),
        ("7203", "Toyota Motor", "JPY"),
        ("6758", "Sony Group", "JPY"),
        ("9984", "SoftBank Group", "JPY")
    ];

    private const string AsxNote =
        "Assumed from tax year 2026: on 2026-11-27 Inland Revenue's FIF Australian listed share exemption tool showed the exemption for 1 April 2025 to 31 March 2026 only.";

    private const string AsxCheckedNote =
        "Checked on 2026-11-27 in Inland Revenue's FIF Australian listed share exemption tool: exempt for 1 April 2025 to 31 March 2026.";

    /// <summary>Demo-catalog-tax-years §5.1: the treatment of tax years 2026 and 2027, and the note of each year's row.</summary>
    private static readonly (string Symbol, string Country, string Treatment, string CheckedNote, string Note)[] ExpectedTaxAttributes =
    [
        ("VTI", "US", "Attributing", "", ""),
        ("AAPL", "US", "Attributing", "", ""),
        ("MSFT", "US", "Attributing", "", ""),
        ("AIA", "NZ", "NotForeign", "", ""),
        ("FPH", "NZ", "NotForeign", "", ""),
        ("MEL", "NZ", "NotForeign", "", ""),
        ("BHP", "AU", "ExemptAsxListed", AsxCheckedNote, AsxNote),
        ("CBA", "AU", "ExemptAsxListed", AsxCheckedNote, AsxNote),
        ("WOW", "AU", "ExemptAsxListed", AsxCheckedNote, AsxNote),
        ("SAP", "DE", "Attributing", "", ""),
        ("AIR", "NL", "Attributing", "", ""),
        ("OR", "FR", "Attributing", "", ""),
        ("SHEL", "GB", "Attributing", "", ""),
        ("HSBA", "GB", "Attributing", "", ""),
        ("ULVR", "GB", "Attributing", "", ""),
        ("7203", "JP", "Attributing", "", ""),
        ("6758", "JP", "Attributing", "", ""),
        ("9984", "JP", "Attributing", "", "")
    ];

    /// <summary>One line per instrument of the tenant: symbol, country, its rows and who wrote them, by tax year.</summary>
    private static async Task<List<string>> TaxAttributesAsync(ServiceProvider provider, string tenantCode)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == tenantCode);
        var instruments = await db.Instruments.AsNoTracking().Include(row => row.FifTreatments)
            .Where(row => row.TenantId == tenant.Id)
            .ToListAsync();
        return instruments
            .OrderBy(row => row.Symbol, StringComparer.Ordinal)
            .Select(row => $"{row.Symbol}|{row.IssuerCountry}|"
                           + string.Join(",", row.FifTreatments.OrderBy(fif => fif.TaxYear).Select(fif => $"{fif.TaxYear} {fif.Treatment} {fif.Note}"))
                           + "|" + string.Join(",", row.FifTreatments.OrderBy(fif => fif.TaxYear).Select(fif => fif.CreatedBy).Distinct()))
            .ToList();
    }

    /// <summary>Portfolio-purpose §5.1: the instruments of the demo catalog that are Australasian equities. The others are
    /// international equities.</summary>
    private static readonly string[] Australasian = ["AIA", "FPH", "MEL", "BHP", "CBA", "WOW"];

    /// <summary>One line per instrument of the tenant: symbol, its asset category rows and who wrote them.</summary>
    private async Task<List<string>> CategoriesAsync(string tenantCode)
    {
        var rows = await _database.ReadAsync($"""
            SELECT i.[Symbol] + N'|' + ISNULL(CONVERT(nvarchar(3), c.[Category]) + N' ' + CONVERT(nvarchar(3), c.[Percent]), N'')
                   + N'|' + ISNULL(c.[CreatedBy], N'')
            FROM [Instruments] i
            JOIN [Tenants] t ON t.[Id] = i.[TenantId]
            LEFT JOIN [InstrumentAssetCategories] c ON c.[InstrumentId] = i.[Id]
            WHERE t.[Code] = N'{tenantCode}';
            """);
        return rows.Select(row => (string)row[0]!).Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>Each row of tax year 2027 of the demo tenant: its id, instrument, treatment, note and last change.</summary>
    private async Task<string> RowsOf2027Async()
    {
        var rows = await _database.ReadAsync("""
            SELECT f.[Id], i.[Symbol], f.[Treatment], ISNULL(f.[Note], N''), f.[CreatedBy], CONVERT(nvarchar(40), f.[LastModified], 127)
            FROM [InstrumentFifTreatments] f
            JOIN [Instruments] i ON i.[Id] = f.[InstrumentId]
            JOIN [Tenants] t ON t.[Id] = i.[TenantId]
            WHERE f.[TaxYear] = 2027 AND t.[Code] = N'demo'
            ORDER BY f.[Id]
            """);
        return string.Join("\n", rows.Select(row => string.Join("|", row)));
    }

    private static async Task RunAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ICurrencyCatalog>().ReloadAsync();
        await DemoTenantSeed.RunAsync(scope.ServiceProvider, CancellationToken.None);
    }

    private static async Task<SortedDictionary<string, int>> GrantIdsAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == "demo");
        var rows = await db.TenantReports.AsNoTracking()
            .Where(grant => grant.TenantId == tenant.Id)
            .Join(db.Reports, grant => grant.ReportId, report => report.Id, (grant, report) => new { report.Code, grant.Id })
            .ToListAsync();
        return new SortedDictionary<string, int>(rows.ToDictionary(row => row.Code, row => row.Id), StringComparer.Ordinal);
    }

    private static async Task<List<string>> GrantedCodesAsync(ApplicationDbContext db, int tenantId) =>
        await db.TenantReports.AsNoTracking()
            .Where(grant => grant.TenantId == tenantId)
            .Join(db.Reports, grant => grant.ReportId, report => report.Id, (_, report) => report.Code)
            .OrderBy(code => code)
            .ToListAsync();

    private static async Task<string> SnapshotAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenants = await db.Tenants.AsNoTracking()
            .OrderBy(row => row.Id)
            .Select(row => $"{row.Id}|{row.PublicId}|{row.Code}|{row.Name}|{row.ReportingCurrency}|{row.IsActive}|{row.Created:O}")
            .ToListAsync();
        var instruments = await db.Instruments.AsNoTracking()
            .OrderBy(row => row.Id)
            .Select(row => $"{row.Id}|{row.PublicId}|{row.Symbol}|{row.Name}|{row.IsActive}|{row.IssuerCountry}|{row.Created:O}|{row.LastModified:O}")
            .ToListAsync();
        var treatments = await db.InstrumentFifTreatments.AsNoTracking()
            .OrderBy(row => row.Id)
            .Select(row => $"{row.Id}|{row.InstrumentId}|{row.TaxYear}|{row.Treatment}|{row.Note}|{row.LastModified:O}")
            .ToListAsync();
        var grants = await db.TenantReports.AsNoTracking()
            .OrderBy(row => row.Id)
            .Select(row => $"{row.Id}|{row.TenantId}|{row.ReportId}")
            .ToListAsync();
        return string.Join("\n", tenants.Concat(instruments).Concat(treatments).Concat(grants));
    }

    private async Task<string> OtherRowCountsAsync()
    {
        var rows = await _database.ReadAsync("""
            SELECT
                (SELECT COUNT(*) FROM [Users]),
                (SELECT COUNT(*) FROM [AspNetUsers]),
                (SELECT COUNT(*) FROM [Accounts]),
                (SELECT COUNT(*) FROM [Transactions]),
                (SELECT COUNT(*) FROM [Portfolios]),
                (SELECT COUNT(*) FROM [ReportSchedules]),
                (SELECT COUNT(*) FROM [InstrumentPrices]),
                (SELECT COUNT(*) FROM [FxRates])
            """);
        return string.Join("|", rows.Single());
    }

    // Mirrors the DbContext registration in src/Infrastructure/DependencyInjection.cs.
    private ServiceProvider BuildProvider(bool withBroker = false, bool withScreening = false, bool withIdentityChecks = false)
    {
        var services = new ServiceCollection();
        if (withIdentityChecks)
        {
            services.AddSingleton<MyWealthV2.Application.DueDiligence.IIdentityCheckConnections>(
                new MyWealthV2.Infrastructure.IdentityChecks.ConfiguredIdentityCheckConnections([
                    new MyWealthV2.Infrastructure.IdentityChecks.IdentityCheckConnectionSettings("simulator", "Simulator", "NZ", null, null, 10, 1)
                ]));
        }

        if (withScreening)
        {
            services.AddSingleton<MyWealthV2.Application.DueDiligence.IScreeningConnections>(
                new MyWealthV2.Infrastructure.Screening.ConfiguredScreeningConnections([
                    new MyWealthV2.Infrastructure.Screening.ScreeningConnectionSettings("simulator", "Simulator", "NZ", null, null, 10, 1)
                ]));
        }

        if (withBroker)
        {
            services.AddSingleton<IBrokerConnections>(new ConfiguredBrokerConnections([
                new BrokerConnectionSettings("simulator", "Simulator", null, null, 10, 1)
            ]));
        }

        services.AddLogging(logging => logging.AddProvider(_logs));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IUser, NoUser>();
        services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
            options.UseSqlServer(_database.ConnectionString);
        });
        services.AddScoped<ITenantIdAccessor, TenantIdAccessor>();
        services.AddSingleton<ICurrencyCatalog, CurrencyCatalog>();
        return services.BuildServiceProvider();
    }

    // No signed-in caller, as in the --seed-demo command.
    private sealed class NoUser : IUser
    {
        public string? Id => null;

        public List<string>? Roles => null;
    }

    private sealed record LogEntry(LogLevel Level, string Message);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<LogEntry> _entries = new();

        public IReadOnlyCollection<LogEntry> Entries => _entries.ToArray();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(_entries);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(ConcurrentQueue<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                entries.Enqueue(new LogEntry(logLevel, formatter(state, exception)));
        }
    }
}
