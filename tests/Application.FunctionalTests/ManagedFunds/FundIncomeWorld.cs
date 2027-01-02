using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// The fund income test world (docs/features/fund-income.md §1.1), six and a half years early, because no run works out a day that is
/// not final: Thursday 2027-09-30 to Wednesday 10-06 are here Thursday 2021-03-04 to Wednesday 03-10. They are in tax year 2021,
/// which has 365 days, so a holding amount is the example's value divided by 365. The fund starts on the Thursday with an account
/// in NZD (463,399.45 and 30,000 <c>KORU</c> at 10.00) and one in USD (2,000 <c>ACME.SIM</c> and 1,000 <c>GLOBEX.SIM</c>), and its
/// first day of income is the Friday. The prices, the rates and the FIF treatments are there; what happens in the week is added by the
/// methods.
/// </summary>
internal sealed record FundIncomeWorld(FundWorld Fund, Guid Nzd, Guid Usd, Guid Koru, Guid Acme, Guid Globex)
{
    public static readonly DateOnly Thursday = new(2021, 3, 4);
    public static readonly DateOnly Friday = Thursday.AddDays(1);
    public static readonly DateOnly Saturday = Thursday.AddDays(2);
    public static readonly DateOnly Sunday = Thursday.AddDays(3);
    public static readonly DateOnly Monday = Thursday.AddDays(4);
    public static readonly DateOnly Tuesday = Thursday.AddDays(5);
    public static readonly DateOnly Wednesday = Thursday.AddDays(6);

    public Guid FundId => Fund.FundId;

    public string Admin => Fund.Admin;

    /// <summary>The world, with tax settings from the Friday unless <paramref name="stated"/> is false.</summary>
    public static async Task<FundIncomeWorld> CreateAsync(bool stated = true, bool unit = false, string name = "North Advisory", string code = "north-advisory")
    {
        var fund = await FundWorld.ForAsync(name, code, "NZD", "USD");
        await FundValuationDb.StartOnAsync(fund.FundId, Thursday);
        if (unit)
        {
            await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId, new { launchPrice = 1.0934m });
        }

        var world = new FundIncomeWorld(
            fund,
            await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", Thursday, 463_399.45m),
            await FundValuationDb.AddAccountAsync(fund.FundId, "USD", Thursday),
            await AddInstrumentAsync(fund, "KORU", "NZD", FifTreatment.NotForeign),
            await AddInstrumentAsync(fund, "ACME.SIM", "USD", FifTreatment.Attributing),
            await AddInstrumentAsync(fund, "GLOBEX.SIM", "USD", FifTreatment.Attributing));
        foreach (var (day, acme, globex, rate) in new[]
                 {
                     (Thursday, 75.00m, 50.00m, 1.6500m), (Friday, 75.30m, 50.40m, 1.6520m), (Monday, 75.50m, 50.90m, 1.6480m),
                     (Tuesday, 75.60m, 50.90m, 1.6450m), (Wednesday, 74.90m, 50.90m, 1.6400m)
                 })
        {
            await ValuationHttp.AddPriceAsync(world.Koru, "NZD", day, 10m);
            await ValuationHttp.AddPriceAsync(world.Acme, "USD", day, acme);
            await ValuationHttp.AddPriceAsync(world.Globex, "USD", day, globex);
            await ValuationHttp.AddRateAsync("USD", "NZD", day, rate);
        }

        await world.HoldAsync(world.Nzd, world.Koru, 30_000m);
        await world.HoldAsync(world.Usd, world.Acme, 2_000m);
        await world.HoldAsync(world.Usd, world.Globex, 1_000m);
        if (stated)
        {
            await FundIncomeDb.StateAsync(fund.FundId, Friday);
        }

        return world;
    }

    /// <summary>Everything that happens in the week of §1.1: the dividend of <c>KORU</c>, the interest, the sale of
    /// <c>GLOBEX.SIM</c>, the dividend of <c>ACME.SIM</c>, the two fund charges, and the cash that makes the assets of each day those of
    /// the example.</summary>
    public async Task<(Guid Interest, Guid Sale)> AddTheWeekAsync()
    {
        await FundChargeDb.AddRateAsync(FundId, Thursday, 1m);
        await FundChargeDb.AddExpenseAsync(FundId, Thursday);
        await FundIncomeDb.AddKoruDividendAsync(Nzd, Koru, Friday, FundValuationDb.At(Friday, 0));
        var interest = await FundIncomeDb.AddInterestAsync(Nzd, 120.55m, FundValuationDb.At(Friday).AddMinutes(10));
        var sale = await SellAsync(Usd, Globex, 1_000m, 50.90m, FundValuationDb.At(Monday, 15));
        await FundDividends.InsertAsync(Usd, Acme, Wednesday, FundValuationDb.At(Wednesday, 0));
        await MoveCashAsync(Saturday, -162.00m);
        await MoveCashAsync(Monday, 15.80m);
        await MoveCashAsync(Wednesday, -229.16m);
        return (interest, sale);
    }

    public Task<ValuationRun> RunAsync(DateOnly through) => ValuationRunDb.RunAsync(Fund.Tenant.Id, through);

    public Task<List<FundIncome>> StoredAsync() => FundIncomeDb.StoredAsync(FundId);

    /// <summary>An Instrument with one row of treatment, for tax year 2021, or with none.</summary>
    public static async Task<Guid> AddInstrumentAsync(FundWorld fund, string symbol, string currency, FifTreatment? treatment)
    {
        var id = await CustodialHttp.CreateInstrumentAsync(fund.Admin, symbol, currency, price: null);
        if (treatment is { } stated)
        {
            await FundIncomeDb.ClassifyAsync(id, (2021, stated));
        }

        return id;
    }

    /// <summary>Shares that come into a fund account from outside, on the Thursday unless told otherwise.</summary>
    public Task HoldAsync(Guid accountId, Guid instrumentId, decimal quantity, DateOnly? day = null) =>
        PostedBeforeTheEntryCheck.InsertSecurityAsync(
            accountId, "StockIn", instrumentId, quantity, FundValuationDb.At(day ?? Thursday).ToString("O"), cost: quantity * 9m);

    public static Task<Guid> SellAsync(Guid accountId, Guid instrumentId, decimal quantity, decimal price, DateTimeOffset bookedAt) =>
        PostedBeforeTheEntryCheck.InsertSecurityAsync(accountId, "Sell", instrumentId, quantity, bookedAt.ToString("O"), price: price);

    private Task MoveCashAsync(DateOnly day, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(
            Nzd, amount > 0m ? "TransferIn" : "TransferOut", amount, FundValuationDb.At(day, 5).ToString("O"));
}

/// <summary>The fund incomes as the database has them, and what no route writes for a day of the past.</summary>
internal static class FundIncomeDb
{
    /// <summary>The tax settings of a fund from <paramref name="from"/>, stated eleven days before it by the first TenantAdmin of the
    /// Tenant.</summary>
    public static Task<Guid> StateAsync(Guid fundId, DateOnly from) =>
        InDbAsync(async db =>
        {
            var fund = await db.ManagedFunds.IgnoreQueryFilters().SingleAsync(row => row.PublicId == fundId);
            var admin = await db.DomainUsers.IgnoreQueryFilters()
                .Where(user => user.TenantId == fund.TenantId && user.Role == UserRole.TenantAdmin)
                .OrderBy(user => user.Id).Select(user => user.Id).FirstAsync();
            var today = from.AddDays(-11);
            var settings = FundTaxSettings.State(fund, from, admin, today, FundValuationDb.At(today));
            settings.CreatedBy = "test";
            db.FundTaxSettings.Add(settings);
            await db.SaveChangesAsync();
            return settings.PublicId;
        });

    /// <summary>Makes <paramref name="day"/> the last PIE day of a fund (fund-limits R24). No route writes a day of the past.</summary>
    public static Task EndAsync(Guid fundId, DateOnly day) => InDbAsync(db => db.FundTaxSettings.IgnoreQueryFilters()
        .Where(row => db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == fundId))
        .ExecuteUpdateAsync(row => row.SetProperty(item => item.MultiRatePieTo, day)
            .SetProperty(item => item.LastDayStatedByUserId, item => item.StatedByUserId)
            .SetProperty(item => item.LastDayStatedByName, "Tess Admin").SetProperty(item => item.LastDayStatedAt, FundValuationDb.At(day))));

    /// <summary>Replaces the treatment rows of an Instrument.</summary>
    public static Task ClassifyAsync(Guid instrumentId, params (int TaxYear, FifTreatment Treatment)[] rows) =>
        InDbAsync(async db =>
        {
            var instrument = await db.Instruments.IgnoreQueryFilters().Include(row => row.FifTreatments).SingleAsync(row => row.PublicId == instrumentId);
            instrument.SetTaxAttributes(
                CountryOf([.. rows.Select(row => row.Treatment)]),
                [.. rows.Select(row => new FifTreatmentInput(row.TaxYear, row.Treatment, "As the test says."))],
                TaxYear.Of(DateTimeOffset.UtcNow));
            foreach (var treatment in instrument.FifTreatments)
            {
                treatment.CreatedBy ??= "test";
            }

            return await db.SaveChangesAsync();
        });

    /// <summary>An issuer country that agrees with the treatments (instrument-tax-attributes R9).</summary>
    private static string CountryOf(FifTreatment[] treatments) =>
        treatments.Contains(FifTreatment.NotForeign) ? "NZ" : treatments.Contains(FifTreatment.ExemptAsxListed) ? "AU" : "US";

    /// <summary>The dividend of <c>KORU</c>: 0.10 NZD a share with an imputation credit of 0.035, on 30,000 shares.</summary>
    public static Task<long> AddKoruDividendAsync(Guid accountId, Guid instrumentId, DateOnly exDay, DateTimeOffset effectiveAt) =>
        FundDividends.InsertAsync(
            accountId, instrumentId, effectiveAt,
            (tenantId, instrument) => CorporateAction.EnterDividend(
                tenantId, instrument, Domain.CorporateActions.DividendTerms.Create(0.10m, DividendTaxSource.NewZealand, 0.035m, null, null),
                exDay, null, null, null),
            (tenantId, action, account) => CorporateActionEntitlement.CreateDividend(
                tenantId, action, account, 30_000m, new Domain.CorporateActions.DividendSourceAmounts(3_000m, 1_050m, 0m), false, null, effectiveAt));

    /// <summary>Interest that the bank of the fund paid.</summary>
    public static Task<Guid> AddInterestAsync(Guid accountId, decimal amount, DateTimeOffset bookedAt) =>
        InDbAsync(async db =>
        {
            var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
            var interest = Transaction.PostBankInterest(
                account.TenantId, account.Id, account.Currency.Trim(), amount, bookedAt, TransactionSource.BankFeed(Guid.NewGuid()),
                new BankReceipt(DateOnly.FromDateTime(bookedAt.UtcDateTime), "INTEREST", "Harbour Bank", null));
            interest.CreatedBy = "test";
            interest.CashLegs.ForEach(leg => leg.CreatedBy = "test");
            db.Transactions.Add(interest);
            await db.SaveChangesAsync();
            return interest.PublicId;
        });

    /// <summary>A run in which the read of a rate from <paramref name="currency"/> as of <paramref name="day"/> throws, in the income
    /// step only (R25).</summary>
    public static async Task<ValuationRun> RunFailingAsync(int tenantId, DateOnly throughDate, string currency, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var rates = new FundValuationDb.FailingFxRate(services.GetRequiredService<IFxRate>(), currency, day);
        var income = ActivatorUtilities.CreateInstance<WorkOutFundIncome>(services, (IFxRate)rates);
        var run = ActivatorUtilities.CreateInstance<RunValuations>(services, (IWorkOutFundIncome)income);
        return await run.RunAsync(tenantId, throughDate, ValuationRunTrigger.Scheduled, null, CancellationToken.None);
    }

    /// <summary>Marks a Transaction as reversed by another, as a Reversal does.</summary>
    public static Task SetReversedAsync(Guid transactionId) =>
        InDbAsync(async db =>
        {
            var row = await db.Transactions.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.PublicId == transactionId);
            var other = await db.Transactions.IgnoreQueryFilters()
                .Where(item => item.TenantId == row.TenantId && item.Id != row.Id && item.ReversedByTransactionId == null)
                .OrderBy(item => item.Id).Select(item => item.Id).FirstAsync();
            return await db.Transactions.IgnoreQueryFilters().Where(item => item.Id == row.Id)
                .ExecuteUpdateAsync(item => item.SetProperty(transaction => transaction.ReversedByTransactionId, other));
        });

    /// <summary>The fund incomes of a fund in the order of their day, each with its lines in the order they were stored.</summary>
    public static Task<List<FundIncome>> StoredAsync(Guid fundId) =>
        InDbAsync(async db =>
        {
            var id = await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.Id).SingleAsync();
            return await db.FundIncomes.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines.OrderBy(line => line.Id))
                .Where(row => row.ManagedFundId == id).OrderBy(row => row.Date).ToListAsync();
        });

    public static Task<DateOnly?> IncomeThroughAsync(Guid fundId) =>
        InDbAsync(db => db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.IncomeThrough).SingleAsync());

    /// <summary>The ids of rows by their PublicId.</summary>
    public static Task<int> InstrumentIdAsync(Guid publicId) =>
        InDbAsync(db => db.Instruments.IgnoreQueryFilters().Where(row => row.PublicId == publicId).Select(row => row.Id).SingleAsync());

    public static Task<int> TransactionIdAsync(Guid publicId) =>
        InDbAsync(db => db.Transactions.IgnoreQueryFilters().Where(row => row.PublicId == publicId).Select(row => row.Id).SingleAsync());

    public static async Task<T> InDbAsync<T>(Func<ApplicationDbContext, Task<T>> work)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}
