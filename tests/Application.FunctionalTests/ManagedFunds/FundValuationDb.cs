using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The stored fund valuations and the state their tests need (docs/features/fund-valuation.md §10).</summary>
internal static class FundValuationDb
{
    /// <summary>The last final day of the real clock: no fund valuation of a later day exists.</summary>
    public static DateOnly Last => ValuationRunDb.LastFinalDay;

    public static DateTimeOffset At(DateOnly day, int hour = 2) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero);

    /// <summary>Moves the start day of a fund that is not valued yet into the past, which no route does.</summary>
    public static Task StartOnAsync(Guid fundId, DateOnly startDate) =>
        ExecuteAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [ManagedFunds] SET [StartDate] = {startDate} WHERE [PublicId] = {fundId} AND [ValuedThrough] IS NULL"));

    /// <summary>A fund account opened on <paramref name="opened"/>, with <paramref name="cash"/> from that day.</summary>
    public static async Task<Guid> AddAccountAsync(Guid fundId, string currency, DateOnly opened, decimal cash = 0m)
    {
        var id = await FundHttp.InsertAccountAsync(fundId, currency);
        await ValuationRunDb.SetCreatedAsync(id, opened);
        if (cash != 0m)
        {
            await FundAccountHttp.AddCashAsync(id, cash, At(opened));
        }

        return id;
    }

    /// <summary>The fund valuations of a fund in the order of their day, each with its lines in the order they were
    /// stored.</summary>
    public static async Task<List<FundValuation>> StoredAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.Id).SingleAsync();
        return await db.FundValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines.OrderBy(line => line.Id))
            .Where(row => row.ManagedFundId == id).OrderBy(row => row.Date).ToListAsync();
    }

    public static async Task<DateOnly?> ValuedThroughAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.ValuedThrough).SingleAsync();
    }

    /// <summary>A run in which the read of a rate from <paramref name="currency"/> as of <paramref name="day"/> throws, in
    /// the fund step only (R21).</summary>
    public static async Task<ValuationRun> RunFailingAsync(int tenantId, DateOnly throughDate, string currency, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var rates = new FailingFxRate(services.GetRequiredService<IFxRate>(), currency, day);
        var store = ActivatorUtilities.CreateInstance<StoreFundValuations>(services, (IFxRate)rates);
        var run = ActivatorUtilities.CreateInstance<RunValuations>(services, (IStoreFundValuations)store);
        return await run.RunAsync(tenantId, throughDate, ValuationRunTrigger.Scheduled, null, CancellationToken.None);
    }

    public static (int Processed, int Failed, int Waiting, int Days, int Incomplete) Counts(ValuationRun run) =>
        (run.FundsProcessed, run.FundsFailed, run.FundsWaiting, run.FundDaysValued, run.FundDaysIncomplete);

    private static async Task ExecuteAsync(Func<ApplicationDbContext, Task> action)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>A rate source whose read of one currency as of one day throws.</summary>
    internal sealed class FailingFxRate(IFxRate inner, string currency, DateOnly day) : IFxRate
    {
        public Task<decimal> GetRateAsync(string from, string to, DateTimeOffset? asOf = null, CancellationToken cancellationToken = default) =>
            inner.GetRateAsync(from, to, asOf, cancellationToken);

        public Task<FxRateReading> GetRateDetailAsync(
            string from, string to, DateTimeOffset asOf, CancellationToken cancellationToken = default, DateTimeOffset? storedBefore = null) =>
            from == currency && DateOnly.FromDateTime(asOf.UtcDateTime) == day
                ? throw new InvalidOperationException($"The rate of {from} on {day} failed on purpose.")
                : inner.GetRateDetailAsync(from, to, asOf, cancellationToken, storedBefore);

        public Task<PagedList<StoredFxRate>> ListRatesAsync(
            string baseCurrency, string quoteCurrency, DateOnly? from, DateOnly? to, int page, int pageSize,
            CancellationToken cancellationToken = default) =>
            inner.ListRatesAsync(baseCurrency, quoteCurrency, from, to, page, pageSize, cancellationToken);
    }
}
