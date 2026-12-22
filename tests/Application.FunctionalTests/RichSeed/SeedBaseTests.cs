using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static TestApp;

// rich-seed-outside-development R6–R9: the seed base. Every row is written only where it is missing.
[Parallelizable]
public class SeedBaseTests : TestBase
{
    private const string Password = "Seed-base-password-1";

    [Test]
    public async Task OnADemoTenantWithoutPeople_WritesTheFivePeople_WithThePassword()
    {
        await RunDemoSeedAsync();

        await EnsureBaseAsync();

        var people = await PeopleOfDemoAsync();
        people.Count.ShouldBe(5);
        Person(people, DevelopmentIdentitySeeder.TenantAdminEmail).ShouldBe((UserRole.TenantAdmin, "Tenant Admin", UserStatus.Active));
        Person(people, DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail).ShouldBe((UserRole.TenantAdmin, "Tenant Admin B", UserStatus.Active));
        Person(people, DevelopmentIdentitySeeder.AdviserEmail).ShouldBe((UserRole.Adviser, "Demo Adviser", UserStatus.Active));
        Person(people, TestSeed.DemoCustomerEmail).ShouldBe((UserRole.Customer, "Demo Customer", UserStatus.Active));
        // Compliance-role R28: the fifth person, a ComplianceOfficer.
        Person(people, "compliance-officer@localhost").ShouldBe((UserRole.ComplianceOfficer, "Compliance Officer", UserStatus.Active));
        people.Single(row => row.Email == "compliance-officer@localhost").AdviserId.ShouldBeNull();
        var adviser = people.Single(row => row.Email == DevelopmentIdentitySeeder.AdviserEmail);
        people.Single(row => row.Email == TestSeed.DemoCustomerEmail).AdviserId.ShouldBe(adviser.Id);

        foreach (var person in people)
        {
            (await CheckPasswordAsync(person.Email, Password, DevelopmentIdentitySeeder.DemoTenantCode)).ShouldBeTrue(person.Email);
            (await EmailConfirmedAsync(person)).ShouldBeTrue(person.Email);
        }
    }

    [Test]
    public async Task OnADemoTenantWithoutSettings_WritesTheFirmSettings()
    {
        await RunDemoSeedAsync();

        await EnsureBaseAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);

        var clientMoney = await db.ClientMoneyAccounts.AsNoTracking().Where(row => row.TenantId == demo.Id).ToListAsync();
        clientMoney.Select(row => (row.Currency.Trim(), row.AccountNumber, row.BankConnection, row.IsActive))
            .ShouldBe([("NZD", "SIM-DEMO-NZD", "simulator", true), ("USD", "SIM-DEMO-USD", "simulator", true)], ignoreOrder: true);

        var safekeeping = await db.SafekeepingAccounts.AsNoTracking().Where(row => row.TenantId == demo.Id).ToListAsync();
        safekeeping.Select(row => (row.Currency.Trim(), row.AccountNumber, row.CustodianConnection, row.IsActive))
            .ShouldBe([("NZD", "SIM-DEMO-CUSTODY-NZD", "simulator", true), ("USD", "SIM-DEMO-CUSTODY-USD", "simulator", true)], ignoreOrder: true);

        var advisoryFees = await db.AdvisoryFeeSchedules.AsNoTracking().Where(row => row.TenantId == demo.Id).ToListAsync();
        advisoryFees.Select(row => (row.Currency.Trim(), row.EffectiveFrom))
            .ShouldBe([("NZD", new DateOnly(2026, 1, 1)), ("USD", new DateOnly(2026, 1, 1))], ignoreOrder: true);

        var tradeFees = await db.TradeFeeSchedules.AsNoTracking().Where(row => row.TenantId == demo.Id).ToListAsync();
        tradeFees.ShouldHaveSingleItem().QuoteCurrency.Trim().ShouldBe("USD");

        // The functional host has the market data connection `simulator`.
        var simulated = await db.Instruments.AsNoTracking().Include(row => row.FifTreatments)
            .Where(row => row.TenantId == demo.Id && row.Symbol.EndsWith(".SIM"))
            .ToListAsync();
        simulated.Select(row => (row.Symbol, row.QuoteCurrency.Trim(), row.IssuerCountry, row.IsActive))
            .ShouldBe([("ACME.SIM", "USD", "US", true), ("KIWI.SIM", "NZD", "NZ", true)], ignoreOrder: true);
        // Demo-catalog-tax-years R1: both tax years, with the same treatment.
        simulated.Select(row => (row.Symbol, string.Join(",", row.FifTreatments.OrderBy(fif => fif.TaxYear).Select(fif => $"{fif.TaxYear} {fif.Treatment}"))))
            .ShouldBe([("ACME.SIM", "2026 Attributing,2027 Attributing"), ("KIWI.SIM", "2026 NotForeign,2027 NotForeign")], ignoreOrder: true);
    }

    // Portfolio-purpose R31: the asset category of each simulated instrument.
    [Test]
    public async Task TheSimulatedInstruments_AreCategorised()
    {
        await RunDemoSeedAsync();

        await EnsureBaseAsync();
        await EnsureBaseAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var simulated = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Instruments.AsNoTracking()
            .Include(row => row.AssetCategories)
            .Where(row => row.Symbol.EndsWith(".SIM"))
            .ToListAsync();
        simulated.Select(row => (row.Symbol, string.Join(",", row.AssetCategories.Select(rows => $"{rows.Category} {rows.Percent}"))))
            .ShouldBe([("ACME.SIM", "InternationalEquities 100"), ("KIWI.SIM", "AustralasianEquities 100")], ignoreOrder: true);
    }

    // Demo-catalog-tax-years R5, R10: the simulated instruments with only the row an earlier seed wrote get the row of
    // tax year 2026, and the row of 2027 stays as it was.
    [Test]
    public async Task OnSimulatedInstrumentsAsAnEarlierSeedWroteThem_AddsTheRowOf2026()
    {
        await RunDemoSeedAsync();
        await EnsureBaseAsync();
        List<int> rowsOf2027;
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var simulated = db.Instruments.Where(row => row.Symbol.EndsWith(".SIM")).Select(row => row.Id);
            await db.InstrumentFifTreatments.Where(row => row.TaxYear == 2026 && simulated.Contains(row.InstrumentId)).ExecuteDeleteAsync();
            rowsOf2027 = await db.InstrumentFifTreatments.Where(row => simulated.Contains(row.InstrumentId))
                .OrderBy(row => row.Id).Select(row => row.Id).ToListAsync();
        }

        rowsOf2027.Count.ShouldBe(2);

        await EnsureBaseAsync();

        using var check = FunctionalTestSetup.ScopeFactory.CreateScope();
        var after = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().Instruments.AsNoTracking()
            .Include(row => row.FifTreatments)
            .Where(row => row.Symbol.EndsWith(".SIM"))
            .ToListAsync();
        after.Select(row => (row.Symbol, string.Join(",", row.FifTreatments.OrderBy(fif => fif.TaxYear).Select(fif => $"{fif.TaxYear} {fif.Treatment}"))))
            .ShouldBe([("ACME.SIM", "2026 Attributing,2027 Attributing"), ("KIWI.SIM", "2026 NotForeign,2027 NotForeign")], ignoreOrder: true);
        after.SelectMany(row => row.FifTreatments).Where(row => row.TaxYear == 2027).Select(row => row.Id).Order()
            .ShouldBe(rowsOf2027);
    }

    [Test]
    public async Task WritesNoAccountTransactionHoldingPriceOrRate()
    {
        await RunDemoSeedAsync();
        var before = await LedgerAndMarketCountsAsync();

        await EnsureBaseAsync();

        (await LedgerAndMarketCountsAsync()).ShouldBe(before);
    }

    [Test]
    public async Task OnADevelopmentDatabase_WritesNothing()
    {
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            await DevelopmentIdentitySeeder.SeedFirmsAsync(scope.ServiceProvider, CancellationToken.None);
            await TestSeed.SeedAsync(scope.ServiceProvider, CancellationToken.None);
        }

        var before = await BaseCountsAsync();

        await EnsureBaseAsync();

        (await BaseCountsAsync()).ShouldBe(before);
    }

    [Test]
    public async Task KeepsAClientMoneyAccountTheOperatorAdded_AndAddsNoneInItsCurrency()
    {
        await RunDemoSeedAsync();
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = await db.Tenants.SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);
            var usd = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == "USD");
            var added = ClientMoneyAccount.Create(demo.Id, usd, "Operator Bank", "Operator Trust Account", "OP-0001", "simulator");
            added.CreatedBy = "operator";
            db.ClientMoneyAccounts.Add(added);
            await db.SaveChangesAsync();
        }

        await EnsureBaseAsync();

        using var check = FunctionalTestSetup.ScopeFactory.CreateScope();
        var rows = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().ClientMoneyAccounts.AsNoTracking()
            .Where(row => row.IsActive)
            .Select(row => new { Currency = row.Currency.Trim(), row.AccountNumber })
            .ToListAsync();
        rows.Where(row => row.Currency == "USD").ShouldHaveSingleItem().AccountNumber.ShouldBe("OP-0001");
        rows.Where(row => row.Currency == "NZD").ShouldHaveSingleItem().AccountNumber.ShouldBe("SIM-DEMO-NZD");
    }

    private static async Task RunDemoSeedAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await DemoTenantSeed.RunAsync(scope.ServiceProvider, CancellationToken.None);
    }

    private static async Task EnsureBaseAsync()
    {
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            await SeedBase.EnsurePeopleAsync(scope.ServiceProvider, Password, CancellationToken.None);
        }

        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            await SeedBase.EnsureFirmSettingsAsync(scope.ServiceProvider, CancellationToken.None);
        }
    }

    private static (UserRole, string, UserStatus) Person(List<User> people, string email)
    {
        var row = people.Where(person => person.Email == email).ShouldHaveSingleItem();
        return (row.Role, row.Name, row.Status);
    }

    private static async Task<List<User>> PeopleOfDemoAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.AsNoTracking()
            .Where(person => db.Tenants.Any(tenant => tenant.Id == person.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .ToListAsync();
    }

    private static async Task<bool> EmailConfirmedAsync(User person)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Users.AsNoTracking().Where(row => row.Id == person.IdentityUserId).Select(row => row.EmailConfirmed).SingleAsync();
    }

    private static async Task<int[]> LedgerAndMarketCountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return
        [
            await db.Accounts.CountAsync(),
            await db.Transactions.CountAsync(),
            await db.Holdings.CountAsync(),
            await db.InstrumentPrices.CountAsync(),
            await db.FxRates.CountAsync(),
            await db.InterestRateSchedules.CountAsync(),
            await db.NominatedBankAccounts.CountAsync()
        ];
    }

    private static async Task<int[]> BaseCountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return
        [
            await db.DomainUsers.CountAsync(),
            await db.Users.CountAsync(),
            await db.ClientMoneyAccounts.CountAsync(),
            await db.SafekeepingAccounts.CountAsync(),
            await db.AdvisoryFeeSchedules.CountAsync(),
            await db.TradeFeeSchedules.CountAsync(),
            await db.Instruments.CountAsync(),
            await db.InstrumentFifTreatments.CountAsync(),
            .. await LedgerAndMarketCountsAsync()
        ];
    }
}
