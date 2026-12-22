using Microsoft.EntityFrameworkCore;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using MyWealthV2.Shared;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

[Parallelizable]
public class TestSeedAccountsTests
{
    [Test]
    public async Task Seed_IsIdempotentForDemoAccountsWhenCustomerExists()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await LoadSeededAsync(db);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await LoadSeededAsync(db);

        first.Select(row => row.Name).ShouldBe([
            "Demo brokerage",
            "Demo cash tin",
            "Demo closed other",
            "Demo custodial brokerage",
            "Demo everyday bank"
        ]);
        second.Select(row => row.PublicId).ShouldBe(first.Select(row => row.PublicId));

        var bank = first.Single(row => row.Name == "Demo everyday bank");
        bank.Type.ShouldBe(AccountType.Bank);
        bank.Currency.ShouldBe("NZD");
        bank.Status.ShouldBe(AccountStatus.Open);
        bank.IsActive.ShouldBeTrue();

        var brokerage = first.Single(row => row.Name == "Demo brokerage");
        brokerage.Type.ShouldBe(AccountType.Brokerage);
        brokerage.Currency.ShouldBe("USD");
        brokerage.Status.ShouldBe(AccountStatus.Open);

        var custodial = first.Single(row => row.Name == "Demo custodial brokerage");
        custodial.Type.ShouldBe(AccountType.Brokerage);
        custodial.CustodyMode.ShouldBe(CustodyMode.Custodial);
        DepositReference.IsValid(custodial.DepositReference?.Value).ShouldBeTrue();
        second.Single(row => row.Name == "Demo custodial brokerage").DepositReference.ShouldBe(custodial.DepositReference);
        custodial.Currency.ShouldBe("USD");
        custodial.Status.ShouldBe(AccountStatus.Open);

        var cash = first.Single(row => row.Name == "Demo cash tin");
        cash.Type.ShouldBe(AccountType.Cash);
        cash.Currency.ShouldBe("NZD");
        cash.Status.ShouldBe(AccountStatus.Open);

        var closed = first.Single(row => row.Name == "Demo closed other");
        closed.Type.ShouldBe(AccountType.Other);
        closed.Currency.ShouldBe("NZD");
        closed.Status.ShouldBe(AccountStatus.Closed);
        closed.IsActive.ShouldBeFalse();
    }

    [Test]
    public async Task Seed_OpensFourExternalAccountsAndOneCustodial()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var customer = await db.DomainUsers.SingleAsync(
            row => row.TenantId == tenant.Id && row.Email == "customer@localhost");

        // Read the column itself, so the test proves what is stored, not an entity default.
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, $"""
            SELECT [Name], [CustodyMode] FROM [Accounts] WHERE [CustomerId] = {customer.Id} ORDER BY [Name]
            """);

        rows.Select(row => (string)row[0]).ShouldBe([
            "Demo brokerage",
            "Demo cash tin",
            "Demo closed other",
            "Demo custodial brokerage",
            "Demo everyday bank"
        ]);
        rows.Select(row => (int)row[1]).ShouldBe([
            (int)CustodyMode.External,
            (int)CustodyMode.External,
            (int)CustodyMode.External,
            (int)CustodyMode.Custodial,
            (int)CustodyMode.External
        ]);
    }

    [Test]
    public async Task Seed_AddsFundingAndTwoBuysOnTheDemoCustodialBrokerage()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var account = (await db.Accounts.SingleOrDefaultAsync(
            row => row.TenantId == tenant.Id && row.Name == "Demo custodial brokerage")).ShouldNotBeNull();
        var vti = await db.Instruments.SingleAsync(row => row.TenantId == tenant.Id && row.Symbol == "VTI");
        var aapl = await db.Instruments.SingleAsync(row => row.TenantId == tenant.Id && row.Symbol == "AAPL");
        var nzdt = TimeSpan.FromHours(13);

        var funding = await LoadCashAsync(db, account.Id, "TestSeed-DemoCustodial-Funding");
        funding.Count.ShouldBe(1);
        funding[0].Type.ShouldBe(TransactionType.TransferIn);
        funding[0].Amount.ShouldBe(20000m);
        funding[0].Currency.Trim().ShouldBe("USD");
        (await BookedAtAsync(db, account.Id, "TestSeed-DemoCustodial-Funding"))
            .ShouldBe(new DateTimeOffset(2026, 1, 20, 10, 0, 0, nzdt));

        var buyVti = await LoadSecurityAsync(db, account.Id, "TestSeed-DemoCustodial-BuyVti");
        buyVti.Count.ShouldBe(1);
        buyVti[0].Type.ShouldBe(TransactionType.Buy);
        buyVti[0].CashAmount.ShouldBe(-10000m);
        buyVti[0].Quantity.ShouldBe(40m);
        buyVti[0].CostAmount.ShouldBe(10000m);
        (await BookedAtAsync(db, account.Id, "TestSeed-DemoCustodial-BuyVti"))
            .ShouldBe(new DateTimeOffset(2026, 1, 20, 10, 30, 0, nzdt));

        var buyAapl = await LoadSecurityAsync(db, account.Id, "TestSeed-DemoCustodial-BuyAapl");
        buyAapl.Count.ShouldBe(1);
        buyAapl[0].Type.ShouldBe(TransactionType.Buy);
        buyAapl[0].CashAmount.ShouldBe(-3600m);
        buyAapl[0].Quantity.ShouldBe(20m);
        buyAapl[0].CostAmount.ShouldBe(3600m);
        (await BookedAtAsync(db, account.Id, "TestSeed-DemoCustodial-BuyAapl"))
            .ShouldBe(new DateTimeOffset(2026, 1, 20, 11, 0, 0, nzdt));

        var legs = await db.TransactionCashLegs.Where(row => row.AccountId == account.Id).ToListAsync();
        // Valuation run §9.1 adds a Sell of 10 VTI and a TransferIn of 5,000.00 (TestSeedValuationTests).
        legs.Count.ShouldBe(5);
        legs.ShouldAllBe(row => row.Role != CashLegRole.Fee);
        legs.Sum(row => row.Amount).ShouldBe(13925m);

        var holdings = await db.Holdings.Where(row => row.AccountId == account.Id).ToListAsync();
        holdings.Count.ShouldBe(2);
        var vtiHolding = holdings.Single(row => row.InstrumentId == vti.Id);
        vtiHolding.Quantity.ShouldBe(30m);
        vtiHolding.CostAmount.ShouldBe(7500m);
        var aaplHolding = holdings.Single(row => row.InstrumentId == aapl.Id);
        aaplHolding.Quantity.ShouldBe(20m);
        aaplHolding.CostAmount.ShouldBe(3600m);
    }

    /// <summary>
    /// In-kind transfers R61, §9.1: the positions the AppHost gives the simulator custodian are the net quantities of
    /// the Transactions TestSeed writes on the demo Custodial account, so the first reconciliation agrees.
    /// </summary>
    [Test]
    public async Task Seed_DemoCustodialNetQuantitiesEqualTheSeededCustodianPositions()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var account = await db.Accounts.SingleAsync(
            row => row.TenantId == tenant.Id && row.Name == "Demo custodial brokerage");
        var net = await (
                from leg in db.TransactionSecurityLegs
                join instrument in db.Instruments on leg.InstrumentId equals instrument.Id
                where leg.AccountId == account.Id
                group leg by instrument.Symbol
                into bySymbol
                select new { Symbol = bySymbol.Key, Quantity = bySymbol.Sum(row => row.Quantity) })
            .Where(row => row.Quantity != 0m)
            .ToListAsync();

        net.Select(row => (row.Symbol, row.Quantity)).OrderBy(row => row.Symbol)
            .ShouldBe(SeededCustodialHoldings.Usd.OrderBy(row => row.Symbol));
    }

    /// <summary>
    /// Demo-catalog-tax-years R12: every instrument a Transaction of TestSeed names is classified for the tax year the
    /// Transaction is booked in, so no report of seeded data lists it as not classified.
    /// </summary>
    [Test]
    public async Task Seed_ClassifiesEveryInstrumentItsTransactionsNameForTheirTaxYear()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var named = await (
                from leg in db.TransactionSecurityLegs
                join transaction in db.Transactions on leg.TransactionId equals transaction.Id
                where transaction.TenantId == tenant.Id
                select new { transaction.Reference, transaction.BookedAt, leg.InstrumentId })
            .ToListAsync();
        named.AddRange(await (
                from detail in db.TransactionDividendDetails
                join transaction in db.Transactions on detail.TransactionId equals transaction.Id
                where transaction.TenantId == tenant.Id
                select new { transaction.Reference, transaction.BookedAt, detail.InstrumentId })
            .ToListAsync());
        var instruments = await db.Instruments.AsNoTracking().Include(row => row.FifTreatments)
            .Where(row => row.TenantId == tenant.Id)
            .ToDictionaryAsync(row => row.Id);

        named.ShouldNotBeEmpty();
        named.Where(row => instruments[row.InstrumentId].FifTreatmentFor(TaxYear.Of(row.BookedAt)) == FifTreatment.NotClassified)
            .Select(row => $"{row.Reference} {instruments[row.InstrumentId].Symbol} tax year {TaxYear.Of(row.BookedAt)}")
            .ShouldBeEmpty();
    }

    /// <summary>Transaction source R6: every Transaction the seed builds has kind <c>Seed</c> and no source id.</summary>
    [Test]
    public async Task Seed_MarksEveryTransactionItWritesAsSeed()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var customer = await db.DomainUsers.SingleAsync(
            row => row.TenantId == tenant.Id && row.Email == "customer@localhost");
        var first = await LoadCustomerTransactionsAsync(db, customer.Id);

        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await LoadCustomerTransactionsAsync(db, customer.Id);

        first.Select(row => row.Reference).Order().ShouldBe(new[]
        {
            "TestSeed-DemoBrokerage-Buy",
            "TestSeed-DemoBrokerage-Funding",
            "TestSeed-DemoBrokerage-OpeningHoldings",
            "TestSeed-DemoBrokerage-Split",
            "TestSeed-DemoBrokerage-StockIn",
            "TestSeed-DemoCustodial-BuyAapl",
            "TestSeed-DemoCustodial-BuyVti",
            "TestSeed-DemoCustodial-Funding",
            "TestSeed-DemoCustodial-SellVti",
            "TestSeed-DemoCustodial-TransferIn",
            "TestSeed-DemoEverydayBank-OpeningTransfer"
        });
        first.ShouldAllBe(row => row.Source.Kind == TransactionSourceKind.Seed && row.Source.PublicId == null);
        second.Select(row => row.PublicId).ShouldBe(first.Select(row => row.PublicId));
    }

    [Test]
    public async Task Seed_AssignsDemoGrowthToTheCustodialAccountAndNotToTheDemoBrokerage()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var custodial = (await db.Accounts.SingleOrDefaultAsync(
            row => row.TenantId == tenant.Id && row.Name == "Demo custodial brokerage")).ShouldNotBeNull();
        var brokerage = await db.Accounts.SingleAsync(
            row => row.TenantId == tenant.Id && row.Name == "Demo brokerage");
        var growth = await db.Portfolios.SingleAsync(row => row.TenantId == tenant.Id && row.Name == "Demo Growth");

        var active = await db.AccountPortfolioAssignments
            .Where(row => row.AccountId == custodial.Id && row.Status == AssignmentStatus.Active)
            .ToListAsync();
        active.ShouldHaveSingleItem().PortfolioId.ShouldBe(growth.Id);
        (await db.AccountPortfolioAssignments.AnyAsync(
                row => row.AccountId == brokerage.Id && row.Status == AssignmentStatus.Active))
            .ShouldBeFalse();
    }

    // Portfolio-purpose R32, §5.1: "Demo Growth" gets its purpose when the seed creates it, and when it exists with none
    // stated. A purpose a person stated stays, and a name that is not on the firm's list is left out.
    [Test]
    public async Task Seed_StatesThePurposeOfDemoGrowth_AndKeepsWhatAPersonStated()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        const string stated =
            "One fund of United States shares.|Growth over ten years or more. The value can fall a long way in a bad year.|Aggressive,Growth";
        (await PurposeOfDemoGrowthAsync(tenant.Id)).ShouldBe(stated);

        await using (var cleared = OpenDb())
        {
            var growth = await DemoGrowth(cleared, tenant.Id).SingleAsync();
            await cleared.PortfolioSuitedProfiles.Where(row => row.PortfolioId == growth.Id).ExecuteDeleteAsync();
            await cleared.Portfolios.Where(row => row.Id == growth.Id).ExecuteUpdateAsync(set => set
                .SetProperty(row => row.Description, (string?)null)
                .SetProperty(row => row.Objective, (string?)null)
                .SetProperty(row => row.PurposeStatedAt, (DateTimeOffset?)null));
        }

        await using (var again = OpenDb())
        {
            await TestSeed.SeedAsync(again, CancellationToken.None);
        }

        (await PurposeOfDemoGrowthAsync(tenant.Id)).ShouldBe(stated);

        await using (var changed = OpenDb())
        {
            var growth = await DemoGrowth(changed, tenant.Id).SingleAsync();
            growth.StatePurpose(null, "By hand.", [], TimeProvider.System.GetUtcNow());
            await changed.SaveChangesAsync();
        }

        await using (var last = OpenDb())
        {
            await TestSeed.SeedAsync(last, CancellationToken.None);
        }

        (await PurposeOfDemoGrowthAsync(tenant.Id)).ShouldBe("|By hand.|");
    }

    private static IQueryable<Portfolio> DemoGrowth(ApplicationDbContext db, int tenantId) => db.Portfolios
        .Include(row => row.SuitedProfiles)
        .Where(row => row.TenantId == tenantId && row.Name == "Demo Growth");

    private static async Task<string> PurposeOfDemoGrowthAsync(int tenantId)
    {
        await using var db = OpenDb();
        var growth = await DemoGrowth(db, tenantId).AsNoTracking().SingleAsync();
        growth.PurposeStatedAt.HasValue.ShouldBe(growth.HasPurpose);
        return $"{growth.Description}|{growth.Objective}|" + string.Join(",", growth.SuitedProfiles.Select(row => row.Name).Order());
    }

    private static async Task<List<Transaction>> LoadCustomerTransactionsAsync(ApplicationDbContext db, int customerId)
    {
        var accountIds = await db.Accounts.Where(row => row.CustomerId == customerId).Select(row => row.Id).ToListAsync();
        return await db.Transactions.AsNoTracking()
            .Where(row => row.CashLegs.Any(leg => accountIds.Contains(leg.AccountId))
                          || row.SecurityLegs.Any(leg => accountIds.Contains(leg.AccountId)))
            .OrderBy(row => row.Id)
            .ToListAsync();
    }

    private static Task<DateTimeOffset> BookedAtAsync(ApplicationDbContext db, int accountId, string reference) =>
        db.Transactions
            .Where(row => (row.CashLegs.Any(leg => leg.AccountId == accountId)
                           || row.SecurityLegs.Any(leg => leg.AccountId == accountId))
                          && row.Reference == reference)
            .Select(row => row.BookedAt)
            .SingleAsync();

    [Test]
    public async Task Seed_AddsOneTransferInOnTheDemoEverydayBank()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var bank = await db.Accounts.SingleAsync(row => row.TenantId == tenant.Id && row.Name == "Demo everyday bank");
        var rows = await (
            from transaction in db.Transactions
            join leg in db.TransactionCashLegs on transaction.Id equals leg.TransactionId
            where leg.AccountId == bank.Id
                  && transaction.Reference == "TestSeed-DemoEverydayBank-OpeningTransfer"
            select new { transaction.Type, transaction.CreatedBy, leg.Amount, leg.Currency }).ToListAsync();

        rows.Count.ShouldBe(1);
        rows[0].Type.ShouldBe(TransactionType.TransferIn);
        rows[0].Amount.ShouldBe(100m);
        rows[0].Currency.ShouldBe("NZD");
        rows[0].CreatedBy.ShouldBe(TestSeed.CreatedBy);
    }

    [Test]
    public async Task Seed_AddsOneOpeningHoldingsOnTheDemoBrokerageForVti()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await LoadOpeningAsync(db, tenant.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await LoadOpeningAsync(db, tenant.Id);

        first.TransactionPublicId.ShouldNotBe(Guid.Empty);
        second.TransactionPublicId.ShouldBe(first.TransactionPublicId);
        second.HoldingPublicId.ShouldBe(first.HoldingPublicId);

        first.Type.ShouldBe(TransactionType.OpeningHoldings);
        first.Symbol.ShouldBe("VTI");
        first.Quantity.ShouldBe(10m);
        first.CostAmount.ShouldBe(2500.00m);
        first.CostCurrency.Trim().ShouldBe("USD");
        first.HoldingQuantity.ShouldBe(32m);
        first.HoldingCostAmount.ShouldBe(3800.00m);
        first.HoldingCostCurrency.Trim().ShouldBe("USD");
        first.CreatedBy.ShouldBe(TestSeed.CreatedBy);
        first.CashLegCount.ShouldBe(0);
    }

    [Test]
    public async Task Seed_AddsFundingBuyAndStockInOnTheDemoBrokerage()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        await TestSeed.SeedAsync(db, CancellationToken.None);

        var account = await db.Accounts.SingleAsync(row => row.TenantId == tenant.Id && row.Name == "Demo brokerage");
        var vti = await db.Instruments.SingleAsync(row => row.TenantId == tenant.Id && row.Symbol == "VTI");

        var funding = await LoadCashAsync(db, account.Id, "TestSeed-DemoBrokerage-Funding");
        funding.Count.ShouldBe(1);
        funding[0].Type.ShouldBe(TransactionType.TransferIn);
        funding[0].Amount.ShouldBe(1000m);
        funding[0].Currency.Trim().ShouldBe("USD");

        var buy = await LoadSecurityAsync(db, account.Id, "TestSeed-DemoBrokerage-Buy");
        buy.Count.ShouldBe(1);
        buy[0].Type.ShouldBe(TransactionType.Buy);
        buy[0].CashAmount.ShouldBe(-500m);
        buy[0].Quantity.ShouldBe(2m);
        buy[0].CostAmount.ShouldBe(500m);

        var stockIn = await LoadSecurityAsync(db, account.Id, "TestSeed-DemoBrokerage-StockIn");
        stockIn.Count.ShouldBe(1);
        stockIn[0].Type.ShouldBe(TransactionType.StockIn);
        stockIn[0].CashCount.ShouldBe(0);
        stockIn[0].Quantity.ShouldBe(4m);
        stockIn[0].CostAmount.ShouldBe(800m);

        var holding = await db.Holdings.SingleAsync(row => row.AccountId == account.Id && row.InstrumentId == vti.Id);
        holding.Quantity.ShouldBe(32m);
        holding.CostAmount.ShouldBe(3800m);
    }

    [Test]
    public async Task Seed_AddsOneSplitOnTheDemoBrokerageHolding()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var account = await db.Accounts.SingleAsync(row => row.TenantId == tenant.Id && row.Name == "Demo brokerage");
        var first = await LoadSecurityAsync(db, account.Id, "TestSeed-DemoBrokerage-Split");
        var firstId = await db.Transactions
            .Where(row => (row.CashLegs.Any(leg => leg.AccountId == account.Id) || row.SecurityLegs.Any(leg => leg.AccountId == account.Id)) && row.Reference == "TestSeed-DemoBrokerage-Split")
            .Select(row => row.PublicId)
            .SingleAsync();

        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await LoadSecurityAsync(db, account.Id, "TestSeed-DemoBrokerage-Split");
        var secondId = await db.Transactions
            .Where(row => (row.CashLegs.Any(leg => leg.AccountId == account.Id) || row.SecurityLegs.Any(leg => leg.AccountId == account.Id)) && row.Reference == "TestSeed-DemoBrokerage-Split")
            .Select(row => row.PublicId)
            .SingleAsync();

        first.Count.ShouldBe(1);
        first[0].Type.ShouldBe(TransactionType.Split);
        first[0].CashCount.ShouldBe(0);
        first[0].Quantity.ShouldBe(16m);
        first[0].CostAmount.ShouldBe(0m);
        second.Count.ShouldBe(1);
        secondId.ShouldBe(firstId);

        var vti = await db.Instruments.SingleAsync(row => row.TenantId == tenant.Id && row.Symbol == "VTI");
        var holding = await db.Holdings.SingleAsync(row => row.AccountId == account.Id && row.InstrumentId == vti.Id);
        holding.Quantity.ShouldBe(32m);
        holding.CostAmount.ShouldBe(3800m);
    }

    [Test]
    public async Task Seed_AddsOneUsdTradeFeeScheduleAfterTheCutOff()
    {
        await using var db = OpenDb();
        var tenant = await EnsureDemoTenantAsync(db);
        var adviser = await EnsurePersonAsync(
            db, tenant, UserRole.Adviser, "Demo Adviser", DevelopmentIdentitySeeder.AdviserEmail);
        await EnsurePersonAsync(
            db, tenant, UserRole.Customer, "Demo Customer", "customer@localhost", adviser.Id);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await TestSeed.SeedAsync(db, CancellationToken.None);
        var first = await LoadSchedulesAsync(db, tenant.Id);
        await TestSeed.SeedAsync(db, CancellationToken.None);
        var second = await LoadSchedulesAsync(db, tenant.Id);

        var schedule = first.ShouldHaveSingleItem();
        second.Select(row => row.PublicId).ShouldBe([schedule.PublicId]);
        schedule.QuoteCurrency.ShouldBe("USD");
        schedule.Minimum.ShouldBeGreaterThan(0m);
        schedule.Bands.Count.ShouldBe(2);
        schedule.CreatedBy.ShouldBe(TestSeed.CreatedBy);
        schedule.EffectiveFrom.ShouldBeGreaterThan(today);
        var latestTrade = await (
                from leg in db.TransactionSecurityLegs
                join transaction in db.Transactions on leg.TransactionId equals transaction.Id
                join instrument in db.Instruments on leg.InstrumentId equals instrument.Id
                where transaction.TenantId == tenant.Id
                      && (transaction.Type == TransactionType.Buy || transaction.Type == TransactionType.Sell)
                      && instrument.QuoteCurrency == "USD"
                select (DateTimeOffset?)transaction.BookedAt)
            .MaxAsync();
        if (latestTrade is { } booked)
        {
            schedule.EffectiveFrom.ShouldBeGreaterThan(DateOnly.FromDateTime(booked.UtcDateTime));
        }
    }

    private static Task<List<TradeFeeSchedule>> LoadSchedulesAsync(ApplicationDbContext db, int tenantId) =>
        db.TradeFeeSchedules.AsNoTracking()
            .Include(row => row.BandRows)
            .Where(row => row.TenantId == tenantId)
            .ToListAsync();

    private static async Task<List<(TransactionType Type, decimal Amount, string Currency)>> LoadCashAsync(
        ApplicationDbContext db,
        int accountId,
        string reference)
    {
        var rows = await (
            from transaction in db.Transactions
            join leg in db.TransactionCashLegs on transaction.Id equals leg.TransactionId
            where leg.AccountId == accountId && transaction.Reference == reference
            select new { transaction.Type, leg.Amount, leg.Currency }).ToListAsync();
        return rows.Select(row => (row.Type, row.Amount, row.Currency)).ToList();
    }

    private static async Task<List<(TransactionType Type, decimal? CashAmount, int CashCount, decimal Quantity, decimal CostAmount)>> LoadSecurityAsync(
        ApplicationDbContext db,
        int accountId,
        string reference)
    {
        var transactions = await db.Transactions
            .Where(row => (row.CashLegs.Any(leg => leg.AccountId == accountId) || row.SecurityLegs.Any(leg => leg.AccountId == accountId)) && row.Reference == reference)
            .ToListAsync();
        var result = new List<(TransactionType, decimal?, int, decimal, decimal)>();
        foreach (var transaction in transactions)
        {
            var cash = await db.TransactionCashLegs.Where(row => row.TransactionId == transaction.Id).ToListAsync();
            var security = await db.TransactionSecurityLegs.SingleAsync(row => row.TransactionId == transaction.Id);
            result.Add((transaction.Type, cash.SingleOrDefault()?.Amount, cash.Count, security.Quantity, security.CostAmount));
        }

        return result;
    }

    private static async Task<SeededOpening> LoadOpeningAsync(ApplicationDbContext db, int tenantId)
    {
        var account = await db.Accounts.SingleAsync(
            row => row.TenantId == tenantId && row.Name == "Demo brokerage");
        var transaction = await db.Transactions.SingleAsync(
            row => (row.CashLegs.Any(leg => leg.AccountId == account.Id) || row.SecurityLegs.Any(leg => leg.AccountId == account.Id)) && row.Reference == "TestSeed-DemoBrokerage-OpeningHoldings");
        var leg = await db.TransactionSecurityLegs.SingleAsync(row => row.TransactionId == transaction.Id);
        var instrument = await db.Instruments.SingleAsync(row => row.Id == leg.InstrumentId);
        var holding = await db.Holdings.SingleAsync(
            row => row.AccountId == account.Id && row.InstrumentId == instrument.Id);
        var cashLegCount = await db.TransactionCashLegs.CountAsync(row => row.TransactionId == transaction.Id);

        return new SeededOpening(
            transaction.PublicId,
            transaction.Type,
            transaction.CreatedBy,
            instrument.Symbol,
            leg.Quantity,
            leg.CostAmount,
            leg.CostCurrency,
            holding.PublicId,
            holding.Quantity,
            holding.CostAmount,
            holding.CostCurrency,
            cashLegCount);
    }

    private sealed record SeededOpening(
        Guid TransactionPublicId,
        TransactionType Type,
        string? CreatedBy,
        string Symbol,
        decimal Quantity,
        decimal CostAmount,
        string CostCurrency,
        Guid HoldingPublicId,
        decimal HoldingQuantity,
        decimal HoldingCostAmount,
        string HoldingCostCurrency,
        int CashLegCount);

    private static async Task<Tenant> EnsureDemoTenantAsync(ApplicationDbContext db)
    {
        var existing = await db.Tenants.SingleOrDefaultAsync(
            row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);
        if (existing is not null)
        {
            return existing;
        }

        var tenant = Tenant.Create(
            DevelopmentIdentitySeeder.DemoTenantName,
            DevelopmentIdentitySeeder.DemoTenantCode,
            Currency.Create("NZD", "New Zealand Dollar", 2));
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        return tenant;
    }

    private static async Task<User> EnsurePersonAsync(
        ApplicationDbContext db,
        Tenant tenant,
        UserRole role,
        string name,
        string email,
        int? adviserId = null)
    {
        var existing = await db.DomainUsers.SingleOrDefaultAsync(
            row => row.TenantId == tenant.Id && row.Email == email);
        if (existing is not null)
        {
            return existing;
        }

        var publicId = Guid.NewGuid();
        var identity = new ApplicationUser
        {
            UserName = publicId.ToString(),
            Email = email,
            EmailConfirmed = true,
            TenantId = tenant.Id
        };
        db.Users.Add(identity);
        await db.SaveChangesAsync();

        var person = User.Create(role, name, email, identity.Id, tenant.Id, adviserId, publicId: publicId);
        db.DomainUsers.Add(person);
        await db.SaveChangesAsync();
        return person;
    }

    private static async Task<List<Account>> LoadSeededAsync(ApplicationDbContext db)
    {
        var tenant = await db.Tenants.SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);
        var customer = await db.DomainUsers.SingleAsync(
            row => row.TenantId == tenant.Id && row.Email == "customer@localhost");
        return await db.Accounts.AsNoTracking()
            .Where(row => row.CustomerId == customer.Id)
            .OrderBy(row => row.Name)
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
