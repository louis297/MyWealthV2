using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>A unit holder of the fund tax world: a Customer with one Custodial account in NZD.</summary>
internal sealed record TaxHolder(User Customer, Guid AccountId, int Account);

/// <summary>
/// The fund tax test world (docs/features/fund-tax.md §1.1), six years early, because no run works out a day that is not final:
/// Wednesday 2027-12-29 to Monday 2028-01-03 are here Wednesday 2021-12-29 to Monday 2022-01-03, which have the same weekdays and are in
/// quarter 3 of tax year 2022. The fund starts on the Tuesday before with 1,000,000.00 NZD and a unit at 1.0000, and A to E hold
/// 1,000,000 units from that day. Its tax settings are from the Wednesday. The fund incomes of the three days have the figures of the
/// example: they are given, not worked out.
/// </summary>
internal sealed record FundTaxWorld(FundWorld Fund, Guid CashAccountId, TaxHolder A, TaxHolder B, TaxHolder C, TaxHolder D, TaxHolder E)
{
    public static readonly DateOnly Tuesday = new(2021, 12, 28);
    public static readonly DateOnly Wednesday = Tuesday.AddDays(1);
    public static readonly DateOnly Thursday = Tuesday.AddDays(2);
    public static readonly DateOnly Friday = Tuesday.AddDays(3);
    public static readonly DateOnly Saturday = Tuesday.AddDays(4);
    public static readonly DateOnly Sunday = Tuesday.AddDays(5);
    public static readonly DateOnly Monday = Tuesday.AddDays(6);

    public Guid FundId => Fund.FundId;

    public string Admin => Fund.Admin;

    public IReadOnlyList<TaxHolder> Holders => [A, B, C, D, E];

    /// <summary>The fund with its unit holders on the Tuesday, which is valued and priced. No tax settings, no income and no notice
    /// yet.</summary>
    public static async Task<FundTaxWorld> LaunchAsync(string name = "North Advisory", string code = "north-advisory", object? settings = null)
    {
        var fund = await FundWorld.ForAsync(name, code, "NZD");
        await FundValuationDb.StartOnAsync(fund.FundId, Tuesday);
        var cash = await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", Tuesday, 1_000_000m);
        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId, settings);
        await ValuationRunDb.RunAsync(fund.Tenant.Id, Tuesday);

        var (ann, bob) = (fund.People.Adviser.Id, fund.People.OtherCustomer.AdviserId!.Value);
        async Task<TaxHolder> HolderAsync(User customer, string account, decimal units)
        {
            var id = await CustodialHttp.OpenCustodialAsync(fund.Admin, customer.PublicId, account, "NZD");
            await ValuationRunDb.SetCreatedAsync(id, Tuesday);
            await FundUnitDb.IssueAsync(fund.FundId, id, Tuesday, units);
            await FundTaxDb.SaveProfileAsync(customer);
            return new TaxHolder(customer, id, (await FundAccountHttp.FindAsync(id)).Id);
        }

        Task<User> PersonAsync(string first, int adviser) => TestApp.CreatePersonAsync(
            UserRole.Customer, $"{first} Holder", $"{first.ToLowerInvariant()}@{code}.example", "Password1!", fund.Tenant.Id, adviser);

        return new FundTaxWorld(
            fund, cash,
            await HolderAsync(fund.People.Customer, "A NZD", 400_000m),
            await HolderAsync(fund.People.OtherCustomer, "B NZD", 200_000m),
            await HolderAsync(await PersonAsync("Cara", ann), "C NZD", 120_000m),
            await HolderAsync(await PersonAsync("Dale", ann), "D NZD", 80_000m),
            await HolderAsync(await PersonAsync("Evan", bob), "E NZD", 200_000m));
    }

    /// <summary>The world through the Friday: E left on the Thursday, the three days have the income of the example, and A to D have
    /// notified their rates. No day is attributed yet.</summary>
    public static async Task<FundTaxWorld> CreateAsync(
        string name = "North Advisory", string code = "north-advisory", bool complete = true, object? settings = null)
    {
        var world = await LaunchAsync(name, code, settings);
        await DealingDb.RedeemAsync(world.FundId, world.E.AccountId, RedemptionForm.All, null, Thursday);
        await world.RunAsync(Friday);
        await world.NotifyAsync();
        await FundIncomeDb.StateAsync(world.FundId, Wednesday);
        await FundTaxDb.AddIncomesAsync(
            world.FundId,
            (Wednesday, 5_000.00m, 350.00m, 0m, true), (Thursday, -800.00m, 0m, 0m, complete), (Friday, 300.00m, 0m, 400.00m, true));
        return world;
    }

    /// <summary>The world with the quarter worked out by the run of the Sunday.</summary>
    public static async Task<FundTaxWorld> WorkedOutAsync(
        string name = "North Advisory", string code = "north-advisory", bool complete = true, object? settings = null)
    {
        var world = await CreateAsync(name, code, complete, settings);
        await world.RunAsync(Sunday);
        return world;
    }

    /// <summary>The world with the tax applied at the price of the Monday, 1.0420.</summary>
    public static async Task<FundTaxWorld> AppliedAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await WorkedOutAsync(name, code);
        await world.RiseAsync();
        await world.RunAsync(Monday);
        return world;
    }

    /// <summary>The last day of quarter 4 that no run values: the days between it and the Monday are left out
    /// (<see cref="FundTaxDb.SkipToAsync"/>).</summary>
    private static readonly DateOnly SkippedTo = new(2022, 3, 28);

    /// <summary>The day of quarter 4 on which the fund has the income of the quarter (docs/features/fund-tax-statements.md §1.1, six years
    /// early).</summary>
    public static readonly DateOnly DayOfIncome = SkippedTo.AddDays(1);

    public static readonly DateOnly EndOfMarch = new(2022, 3, 31);

    /// <summary>The pricing day of April on which quarter 4 is applied, a Monday.</summary>
    public static readonly DateOnly MondayOfApril = new(2022, 4, 4);

    /// <summary>The assets of the fund on 31 December and on 31 March: those of the example, and the 200,000.00 that the fund still owes E,
    /// whose redemption no line of the bank has settled here.</summary>
    public const decimal AssetsOfDecember = 1_000_000.00m;
    public const decimal AssetsOfMarch = 1_040_102.36m;

    /// <summary>The world with quarter 3 applied and quarter 4 worked out by the run of the Sunday before the pricing day, with the figures
    /// of docs/features/fund-tax-statements.md §1.1: B told the firm a rate of 28% on 10 February, the income of the quarter is on one
    /// day, and real runs attribute it and work the quarter out.</summary>
    public static async Task<FundTaxWorld> FourthQuarterAsync(string name = "North Advisory", string code = "north-advisory", bool complete = true)
    {
        var world = await AppliedAsync(name, code);
        await FundTaxDb.SetDeductionsAsync(world.FundId, (Wednesday, 27.62m), (Thursday, 854.79m), (Friday, 27.62m));
        await FundTaxDb.NotifyAsync(world.B.Customer, 28m, new DateOnly(2022, 2, 10));
        await FundTaxDb.SkipToAsync(world.FundId, Monday, SkippedTo);
        var assets = (await FundValuationDb.StoredAsync(world.FundId)).Single(row => row.Date == SkippedTo).Assets;
        await world.ChangeAsync(DayOfIncome, AssetsOfMarch - assets);
        await FundTaxDb.RunFailingAsync(world.Fund.Tenant.Id, DayOfIncome, entity => entity is FundIncome);
        await FundTaxDb.AddIncomesAsync(world.FundId, (DayOfIncome, 8_000.00m, 600.00m, 1_000.00m, complete));
        await FundTaxDb.SetDeductionsAsync(world.FundId, (DayOfIncome, 2_513.42m));
        await world.RunAsync(MondayOfApril.AddDays(-1));
        return world;
    }

    /// <summary>The world with both quarters of tax year 2022 applied, the second at the price of 1.0500.</summary>
    public static async Task<FundTaxWorld> YearAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await FourthQuarterAsync(name, code);
        // 839,881.83 of net asset value, after the 120.53 that the fund owes for quarter 3, over 799,884.3281 units.
        await world.ChangeAsync(MondayOfApril, -100m);
        await world.RunAsync(MondayOfApril);
        return world;
    }

    /// <summary>The names, the dates of birth and the addresses of the example on the approved records, D as a company, and the IRD numbers
    /// of A, B, C and of the fund. D and E have <c>irdNumberHeld</c> and no number stored.</summary>
    public async Task<FundTaxWorld> NameAsync()
    {
        await FundTaxDb.NameAsync(A.Customer, "Ada", new DateOnly(1979, 4, 30), "8 Sample Lane", "Auckland 1010");
        await FundTaxDb.NameAsync(B.Customer, "Bo", new DateOnly(1987, 7, 22), "12 Sample Road", "Tauranga 3110");
        await FundTaxDb.NameAsync(C.Customer, "Cy", new DateOnly(1991, 11, 2), "3 Sample Way", "Hamilton 3204");
        await FundTaxDb.NameCompanyAsync(D.Customer, "Delta Example Limited", "4 Sample Quay", "Wellington 6011");
        await FundTaxDb.NameAsync(E.Customer, "Eli", new DateOnly(1968, 1, 21), "15 Sample Street", "Nelson 7010");
        await FundTaxDb.StoreIrdNumberAsync(A.Customer, "35901981");
        await FundTaxDb.StoreIrdNumberAsync(B.Customer, "49098576");
        await FundTaxDb.StoreIrdNumberAsync(C.Customer, "136410132");
        await FundTaxDb.SetFundIrdNumberAsync(FundId, "49091850");
        return this;
    }

    /// <summary>The cash that makes the unit of the Monday worth 1.0420: 833,600.00 over 800,000 units.</summary>
    public Task RiseAsync(decimal amount = 33_600m) => ChangeAsync(Monday, amount);

    /// <summary>Moves the cash of the fund, and so its net asset value, on a day.</summary>
    public Task ChangeAsync(DateOnly day, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(
            CashAccountId, amount > 0m ? "TransferIn" : "TransferOut", amount, FundValuationDb.At(day).ToString("o"));

    public Task<ValuationRun> RunAsync(DateOnly through) => ValuationRunDb.RunAsync(Fund.Tenant.Id, through);

    /// <summary>The notices of the example, in its year.</summary>
    private async Task NotifyAsync()
    {
        await FundTaxDb.NotifyAsync(A.Customer, 28m, new DateOnly(2021, 11, 10));
        await FundTaxDb.NotifyAsync(B.Customer, 17.5m, new DateOnly(2021, 11, 10));
        await FundTaxDb.NotifyAsync(C.Customer, 10.5m, Thursday);
        await FundTaxDb.NotifyAsync(D.Customer, 0m, new DateOnly(2021, 11, 12), HolderKind.Company);
    }

    public Task<List<FundAttribution>> AttributionsAsync() => FundTaxDb.AttributionsAsync(FundId);

    public Task<List<FundTaxQuarter>> QuartersAsync() => FundTaxDb.QuartersAsync(FundId);
}

/// <summary>The tax of a fund as the database has it, and what no route writes for a day of the past.</summary>
internal static class FundTaxDb
{
    /// <summary>A tax profile of a New Zealand resident whose IRD number is held, unless told otherwise. Replaces the saved
    /// one.</summary>
    public static Task SaveProfileAsync(User customer, TaxResidency residency = TaxResidency.NewZealand, bool irdNumberHeld = true) =>
        FundIncomeDb.InDbAsync(async db =>
        {
            var stored = await db.CustomerTaxProfiles.IgnoreQueryFilters().SingleOrDefaultAsync(row => row.UserId == customer.Id);
            if (stored is null)
            {
                var profile = CustomerTaxProfile.Create(
                    customer.TenantId!.Value, customer.Id, residency, irdNumberHeld, null, customer.Id, DateTimeOffset.UtcNow);
                profile.CreatedBy = "test";
                db.CustomerTaxProfiles.Add(profile);
            }
            else
            {
                stored.Set(residency, irdNumberHeld, null, customer.Id, DateTimeOffset.UtcNow);
            }

            return await db.SaveChangesAsync();
        });

    /// <summary>The name, the date of birth and the address of a Customer on their approved record.</summary>
    public static Task NameAsync(User customer, string firstName, DateOnly born, params string[] address) => FundIncomeDb.InDbAsync(async db =>
    {
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE particulars SET [FirstName] = {firstName}, [MiddleNames] = NULL, [FamilyName] = N'Example', [DateOfBirth] = {born},
                [AddressLine1] = {address[0]}, [AddressLine2] = {address[1]}, [AddressCountry] = 'NZ'
            FROM [DueDiligencePersonParticulars] particulars JOIN [DueDiligenceParties] party ON party.[Id] = particulars.[PartyId]
                JOIN [DueDiligenceRecords] record ON record.[Id] = party.[RecordId]
            WHERE record.[CustomerId] = {customer.Id};
            """);
        changed.ShouldBe(1);
        return changed;
    });

    /// <summary>Makes the approved record of a Customer that of a company.</summary>
    public static Task NameCompanyAsync(User customer, string legalName, params string[] address) => FundIncomeDb.InDbAsync(async db =>
    {
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @record int = (SELECT [Id] FROM [DueDiligenceRecords] WHERE [CustomerId] = {customer.Id});
            UPDATE [DueDiligenceRecords] SET [HolderKind] = {(int)HolderKind.Company} WHERE [Id] = @record;
            UPDATE [DueDiligenceParties] SET [Kind] = {(int)PartyKind.Entity} WHERE [RecordId] = @record;
            INSERT INTO [DueDiligenceEntityParticulars] ([SubmissionId], [PartyId], [TenantId], [LegalName], [AddressLine1], [AddressLine2], [AddressCountry])
            SELECT particulars.[SubmissionId], particulars.[PartyId], particulars.[TenantId], {legalName}, {address[0]}, {address[1]}, 'NZ'
            FROM [DueDiligencePersonParticulars] particulars JOIN [DueDiligenceParties] party ON party.[Id] = particulars.[PartyId]
            WHERE party.[RecordId] = @record;
            DELETE particulars FROM [DueDiligencePersonParticulars] particulars JOIN [DueDiligenceParties] party ON party.[Id] = particulars.[PartyId]
            WHERE party.[RecordId] = @record;
            """);
        changed.ShouldBe(4);
        return changed;
    });

    public static Task StoreIrdNumberAsync(User customer, string number) => FundIncomeDb.InDbAsync(async db =>
    {
        var profile = await db.CustomerTaxProfiles.IgnoreQueryFilters().SingleAsync(row => row.UserId == customer.Id);
        profile.StoreIrdNumber(IrdNumber.TryParse(number)!, customer.Id, DateTimeOffset.UtcNow).ShouldBeTrue();
        return await db.SaveChangesAsync();
    });

    public static Task SetFundIrdNumberAsync(Guid fundId, string? number) => FundIncomeDb.InDbAsync(async db =>
    {
        var id = await FundIdAsync(db, fundId);
        (await db.FundTaxSettings.IgnoreQueryFilters().SingleAsync(row => row.ManagedFundId == id)).SetIrdNumber(IrdNumber.TryParse(number));
        return await db.SaveChangesAsync();
    });

    /// <summary>The certificate reference of an Account for a tax year (fund-tax-statements R11).</summary>
    public static Task<string> ReferenceAsync(Guid accountId, int taxYear = 2022) => FundIncomeDb.InDbAsync(async db =>
        $"{(await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId)).DepositReference!.Value}-{taxYear}");

    /// <summary>An investor rate notice that the Customer gave on <paramref name="day"/>.</summary>
    public static Task<Guid> NotifyAsync(User customer, decimal ratePercent, DateOnly day, HolderKind? kind = null) =>
        FundIncomeDb.InDbAsync(async db =>
        {
            var profile = await db.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.UserId == customer.Id);
            var now = DateTimeOffset.UtcNow;
            var notice = InvestorRateNotice.Record(
                customer.TenantId!.Value, customer.Id, profile, kind, ratePercent, day, customer.Id, DateOnly.FromDateTime(now.UtcDateTime), now);
            db.InvestorRateNotices.Add(notice);
            await db.SaveChangesAsync();
            return notice.PublicId;
        });

    /// <summary>The fund incomes of the next days of a fund that is valued through them, with given figures.</summary>
    public static Task AddIncomesAsync(
        Guid fundId, params (DateOnly Day, decimal Taxable, decimal Imputation, decimal ForeignTax, bool Complete)[] days) =>
        FundIncomeDb.InDbAsync(async db =>
        {
            var fund = await db.ManagedFunds.IgnoreQueryFilters().SingleAsync(row => row.PublicId == fundId);
            var settings = await db.FundTaxSettings.IgnoreQueryFilters().SingleAsync(row => row.ManagedFundId == fund.Id);
            foreach (var day in days)
            {
                var valuation = await db.FundValuations.IgnoreQueryFilters().SingleAsync(row => row.ManagedFundId == fund.Id && row.Date == day.Day);
                var income = FundIncome.From(valuation, [], valuation.ValuationRunId, valuation.ValuedAt);
                Set(income, nameof(FundIncome.AssessableIncome), day.Taxable);
                Set(income, nameof(FundIncome.NetAmount), day.Taxable);
                Set(income, nameof(FundIncome.TaxableAmount), day.Taxable);
                Set(income, nameof(FundIncome.ImputationCredits), day.Imputation);
                Set(income, nameof(FundIncome.ForeignTaxCredits), day.ForeignTax);
                Set(income, nameof(FundIncome.Complete), day.Complete);
                Set(income, nameof(FundIncome.IncompleteLines), day.Complete ? 0 : 1);
                db.FundIncomes.Add(income);
                fund.MarkIncomeWorkedOut(settings, day.Day);
            }

            return await db.SaveChangesAsync();
        });

    /// <summary>Moves what the runs stored for <paramref name="from"/>, the last day they valued, to <paramref name="to"/>, so that the next
    /// run starts there: a run of every day of a quarter takes minutes. The days between have no row. Nothing that happened on the day
    /// moves: a register line, a Transaction and an applied quarter keep it.</summary>
    public static Task SkipToAsync(Guid fundId, DateOnly from, DateOnly to) =>
        FundIncomeDb.InDbAsync(async db =>
        {
            var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == fundId);
            (fund.ValuedThrough, fund.PricedThrough, fund.IncomeThrough, fund.AttributedThrough).ShouldBe((from, from, from, from));
            return await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE [StoredValuations] SET [ValuationDate] = {to} WHERE [TenantId] = {fund.TenantId} AND [ValuationDate] = {from};
                UPDATE [FundValuations] SET [ValuationDate] = {to} WHERE [ManagedFundId] = {fund.Id} AND [ValuationDate] = {from};
                UPDATE [UnitPrices] SET [PriceDate] = {to} WHERE [ManagedFundId] = {fund.Id} AND [PriceDate] = {from};
                UPDATE price SET [AsOfDate] = {to} FROM [InstrumentPrices] price JOIN [Instruments] unit ON unit.[Id] = price.[InstrumentId]
                    WHERE unit.[ManagedFundId] = {fund.Id} AND price.[AsOfDate] = {from};
                UPDATE [FundIncomes] SET [IncomeDate] = {to} WHERE [ManagedFundId] = {fund.Id} AND [IncomeDate] = {from};
                UPDATE [FundAttributions] SET [AttributionDate] = {to} WHERE [ManagedFundId] = {fund.Id} AND [AttributionDate] = {from};
                UPDATE [FundLimitChecks] SET [CheckDate] = {to} WHERE [ManagedFundId] = {fund.Id} AND [CheckDate] = {from};
                UPDATE [Accounts] SET [ValuedThrough] = {to} WHERE [TenantId] = {fund.TenantId} AND [ValuedThrough] = {from};
                UPDATE [ManagedFunds] SET [ValuedThrough] = {to}, [PricedThrough] = {to}, [IncomeThrough] = {to}, [AttributedThrough] = {to},
                    [LimitsCheckedThrough] = {to} WHERE [Id] = {fund.Id};
                """);
        });

    /// <summary>Gives a day of income its deductions, and the assessable income that leaves its taxable amount as it is.</summary>
    public static Task SetDeductionsAsync(Guid fundId, params (DateOnly Day, decimal Deductions)[] days) =>
        FundIncomeDb.InDbAsync(async db =>
        {
            var id = await FundIdAsync(db, fundId);
            foreach (var (day, deductions) in days)
            {
                (await db.FundIncomes.IgnoreQueryFilters().Where(row => row.ManagedFundId == id && row.Date == day)
                    .ExecuteUpdateAsync(row => row.SetProperty(income => income.Deductions, deductions)
                        .SetProperty(income => income.AssessableIncome, income => income.TaxableAmount + deductions))).ShouldBe(1);
            }

            return days.Length;
        });

    private static void Set(FundIncome income, string property, object value) => typeof(FundIncome).GetProperty(property)!.SetValue(income, value);

    /// <summary>The attributions of a fund by day, each with its lines by Account.</summary>
    public static Task<List<FundAttribution>> AttributionsAsync(Guid fundId) =>
        FundIncomeDb.InDbAsync(async db =>
        {
            var id = await FundIdAsync(db, fundId);
            return await db.FundAttributions.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines.OrderBy(line => line.AccountId))
                .Where(row => row.ManagedFundId == id).OrderBy(row => row.Date).ToListAsync();
        });

    /// <summary>The tax quarters of a fund, the oldest first, each with its lines by Account.</summary>
    public static Task<List<FundTaxQuarter>> QuartersAsync(Guid fundId) =>
        FundIncomeDb.InDbAsync(async db =>
        {
            var id = await FundIdAsync(db, fundId);
            return await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines.OrderBy(line => line.AccountId))
                .Where(row => row.ManagedFundId == id).OrderBy(row => row.To).ToListAsync();
        });

    public static Task<DateOnly?> AttributedThroughAsync(Guid fundId) =>
        FundIncomeDb.InDbAsync(
            db => db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.AttributedThrough).SingleAsync());

    /// <summary>A run in which the first write of a row that <paramref name="fails"/> names throws (R26).</summary>
    public static async Task<ValuationRun> RunFailingAsync(int tenantId, DateOnly throughDate, Func<object, bool> fails)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyWealthV2.Infrastructure.Data.ApplicationDbContext>();
        db.SavingChanges += (_, _) =>
        {
            if (db.ChangeTracker.Entries().Any(entry => entry.State is EntityState.Added or EntityState.Modified && fails(entry.Entity)))
            {
                throw new InvalidOperationException("The tax of the fund failed on purpose.");
            }
        };
        return await scope.ServiceProvider.GetRequiredService<IRunValuations>()
            .RunAsync(tenantId, throughDate, ValuationRunTrigger.Scheduled, null, CancellationToken.None);
    }

    /// <summary>A Transaction with its legs and the details a tax of a fund gives it.</summary>
    public static Task<Transaction> TransactionAsync(int id) => FundIncomeDb.InDbAsync(db =>
        db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.CashLegs).Include(row => row.SecurityLegs).Include(row => row.UnitDealingDetail)
            .Include(row => row.PaymentDetail).Include(row => row.BankReceiptDetail)
            .SingleAsync(row => row.Id == id));

    /// <summary>The payments of the tax of a fund with what each settled, the oldest first.</summary>
    public static Task<List<FundTaxPayment>> PaymentsAsync(Guid fundId) => FundIncomeDb.InDbAsync(async db =>
    {
        var id = await FundIdAsync(db, fundId);
        return await db.FundTaxPayments.IgnoreQueryFilters().AsNoTracking().Include(row => row.Parts)
            .Where(row => row.ManagedFundId == id).OrderBy(row => row.Id).ToListAsync();
    });

    /// <summary>Puts the last payment of the tax of the fund on a day of the past, as if its line had come then.</summary>
    public static Task BookPaymentOnAsync(Guid fundId, DateOnly day) => FundIncomeDb.InDbAsync(async db =>
    {
        var id = await FundIdAsync(db, fundId);
        var last = await db.FundTaxPayments.IgnoreQueryFilters().Where(row => row.ManagedFundId == id).MaxAsync(row => row.TransactionId);
        var changed = await db.Transactions.IgnoreQueryFilters()
            .Where(row => row.Id == last)
            .ExecuteUpdateAsync(row => row.SetProperty(transaction => transaction.BookedAt, FundValuationDb.At(day, 13)));
        changed.ShouldBe(1);
        return changed;
    });

    /// <summary>Puts the units that the tax of the fund moved on a day of the past, as if the run that applied it had been then.</summary>
    public static Task BookUnitsOnAsync(Guid fundId, DateOnly day) => FundIncomeDb.InDbAsync(async db =>
    {
        var id = await FundIdAsync(db, fundId);
        var changed = await db.Transactions.IgnoreQueryFilters()
            .Where(row => db.FundTaxLines.IgnoreQueryFilters().Any(line => line.FundTaxQuarter.ManagedFundId == id && line.TransactionId == row.Id))
            .ExecuteUpdateAsync(row => row.SetProperty(transaction => transaction.BookedAt, FundValuationDb.At(day, 13)));
        changed.ShouldBeGreaterThan(0);
        return changed;
    });

    private static Task<int> FundIdAsync(MyWealthV2.Infrastructure.Data.ApplicationDbContext db, Guid fundId) =>
        db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.Id).SingleAsync();
}
