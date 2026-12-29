using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>
/// The week of docs/features/fund-limits.md §1.1, five years early, because no run works out a day that is not final: Friday 2028-05-05 to
/// Friday 05-12 are here Friday 2023-05-05 to Friday 05-12, which have the same weekdays. The fund starts on the first Friday with the six
/// ranges, the holdings and the cash of the example. That day is run, and then two Customers hold its 812,400 units, from that day on. It is a
/// multi-rate PIE from the Monday. Nobody classified its Instruments, so its income waits.
/// </summary>
internal sealed record FundLimitWorld(FundWorld Fund, Guid Nzd, Guid Usd, Guid Koru, Guid Newco, Guid Mix)
{
    public static readonly DateOnly Friday = new(2023, 5, 5);
    public static readonly DateOnly Sunday = Friday.AddDays(2);
    public static readonly DateOnly Monday = Friday.AddDays(3);
    public static readonly DateOnly Tuesday = Friday.AddDays(4);
    public static readonly DateOnly Wednesday = Friday.AddDays(5);
    public static readonly DateOnly Thursday = Friday.AddDays(6);
    public static readonly DateOnly NextFriday = Friday.AddDays(7);

    public Guid FundId => Fund.FundId;

    public string Admin => Fund.Admin;

    public int TenantId => Fund.Tenant.Id;

    /// <summary>The ranges of §1.1.</summary>
    public static readonly object[] Ranges =
    [
        Range("CashAndCashEquivalents", 10, 5, 20), Range("InternationalFixedInterest", 5, 0, 10), Range("AustralasianEquities", 45, 35, 50),
        Range("InternationalEquities", 30, 20, 40), Range("ListedProperty", 10, 5, 15), Range("Other", 0, 0, 2)
    ];

    public static object Range(string category, int percent, int? min, int? max) => new { category, percent, min, max };

    public static async Task<FundLimitWorld> CreateAsync(
        string name = "North Advisory", string code = "north-advisory", bool taxed = true, bool ranges = true)
    {
        var fund = await FundWorld.ForAsync(name, code, "NZD", "USD");
        await FundValuationDb.StartOnAsync(fund.FundId, Friday);
        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId, new { launchPrice = 1.0667m });
        var (nzd, usd) = (await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", Friday, 100_000m), await FundValuationDb.AddAccountAsync(fund.FundId, "USD", Friday, 4_000m));
        var koru = await HoldAsync(fund, nzd, "KORU", "NZD", 30_000m, (AssetCategory.AustralasianEquities, 100));
        var haven = await HoldAsync(fund, nzd, "HAVEN", "NZD", 8_450m, (AssetCategory.ListedProperty, 100));
        var acme = await HoldAsync(fund, usd, "ACME.SIM", "USD", 970m, (AssetCategory.InternationalEquities, 100));
        var world = await HoldAsync(
            fund, usd, "WORLD.SIM", "USD", 404m, (AssetCategory.InternationalEquities, 60), (AssetCategory.InternationalFixedInterest, 40));
        var newco = await HoldAsync(fund, usd, "NEWCO.SIM", "USD", 102m, (AssetCategory.InternationalEquities, 100));
        foreach (var (day, price) in new[] { (Friday, 14.40m), (Monday, 14.60m), (Tuesday, 14.75m), (Wednesday, 14.90m), (Thursday, 14.80m), (NextFriday, 14.80m) })
        {
            await ValuationHttp.AddPriceAsync(koru, "NZD", day, price);
            await ValuationHttp.AddPriceAsync(haven, "NZD", day, 10m);
            await ValuationHttp.AddPriceAsync(acme, "USD", day, 100m);
            await ValuationHttp.AddPriceAsync(world, "USD", day, 100m);
            await ValuationHttp.AddPriceAsync(newco, "USD", day, 100m);
            await ValuationHttp.AddRateAsync("USD", "NZD", day, 1.6500m);
        }

        var mix = ranges ? await FundUpdateHttp.AddMixAsync(fund.Admin, fund.FundId, FundUpdateHttp.MixBody(new { rows = Ranges })) : Guid.Empty;

        // The first day is dealt before the units are there, so no run takes their price for money that the fund is owed.
        await ValuationRunDb.RunAsync(fund.Tenant.Id, Friday);
        foreach (var (customer, units) in new[] { (fund.People.Customer, 462_400m), (fund.People.OtherCustomer, 350_000m) })
        {
            var account = await CustodialHttp.OpenCustodialAsync(fund.Admin, customer.PublicId, $"{customer.Name} NZD", "NZD");
            await ValuationRunDb.SetCreatedAsync(account, Friday);
            await FundUnitDb.IssueAsync(fund.FundId, account, Friday, units);
        }

        if (taxed)
        {
            await FundIncomeDb.StateAsync(fund.FundId, Monday);
        }

        return new FundLimitWorld(fund, nzd, usd, koru, newco, mix);
    }

    private static async Task<Guid> HoldAsync(
        FundWorld fund, Guid accountId, string symbol, string currency, decimal quantity, params (AssetCategory Category, int Percent)[] categories)
    {
        var id = await CustodialHttp.CreateInstrumentAsync(fund.Admin, symbol, currency, price: null);
        await FundUpdateWorld.CategoriseAsync(id, categories);
        await PostedBeforeTheEntryCheck.InsertSecurityAsync(
            accountId, "StockIn", id, quantity, FundValuationDb.At(Friday).ToString("O"), cost: quantity * 9m);
        return id;
    }

    /// <summary>The sale of the second Friday, which takes the shares back inside their range.</summary>
    public Task SellAsync() =>
        PostedBeforeTheEntryCheck.InsertSecurityAsync(Nzd, "Sell", Koru, 2_000m, FundValuationDb.At(NextFriday).ToString("O"), price: 14.80m);

    /// <summary>Moves the cash of the fund on a day.</summary>
    public Task ChangeAsync(DateOnly day, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(
            Nzd, amount > 0m ? "TransferIn" : "TransferOut", amount, FundValuationDb.At(day).ToString("O"));

    public Task<ValuationRun> RunAsync(DateOnly through) => ValuationRunDb.RunAsync(TenantId, through);
}

/// <summary>The limits of a fund as the database has them.</summary>
internal static class FundLimitDb
{
    /// <summary>The checks of the fund, by day, each with its lines in the order they were stored.</summary>
    public static Task<List<FundLimitCheck>> ChecksAsync(Guid fundId) => FundIncomeDb.InDbAsync(async db =>
    {
        var id = await FundIdAsync(db, fundId);
        return await db.FundLimitChecks.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines.OrderBy(line => line.Id))
            .Where(row => row.ManagedFundId == id).OrderBy(row => row.Date).ToListAsync();
    });

    /// <summary>The breaches of the fund in the order they were stored, with their assessments.</summary>
    public static Task<List<FundLimitBreach>> BreachesAsync(Guid fundId) => FundIncomeDb.InDbAsync(async db =>
    {
        var id = await FundIdAsync(db, fundId);
        return await db.FundLimitBreaches.IgnoreQueryFilters().AsNoTracking().Include(row => row.Assessments)
            .Where(row => row.ManagedFundId == id).OrderBy(row => row.Id).ToListAsync();
    });

    public static Task<DateOnly?> CheckedThroughAsync(Guid fundId) => FundIncomeDb.InDbAsync(
        db => db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.LimitsCheckedThrough).SingleAsync());

    private static Task<int> FundIdAsync(MyWealthV2.Infrastructure.Data.ApplicationDbContext db, Guid fundId) =>
        db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.Id).SingleAsync();
}
