using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>What a top-up run wrote: the series that got at least one row, and the rows (market-data-on-demand R7).</summary>
public sealed record RichSeedTopUpSummary(int PriceSeries, int PriceRows, int RateSeries, int RateRows);

/// <summary>
/// Market-data-on-demand R1–R7: the top-up run, a run of <c>webapi --seed-rich</c> on a seeded database. It continues
/// every seed-fed series of tenant <c>demo</c> through the run day and writes nothing else. Every row is inserted with
/// the source <see cref="RichSeedMarket.Source"/> and the time of the run, all in one write.
/// </summary>
public static class RichSeedTopUp
{
    public static async Task<RichSeedTopUpSummary> RunAsync(
        IServiceProvider services, RichSeedSettings settings, CancellationToken cancellationToken)
    {
        // R5: the time of the run. It is read from the services passed in, so the run day and FetchedAt agree.
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var runDay = DateOnly.FromDateTime(now.UtcDateTime);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // R2: the prices of every active instrument of tenant demo (rich-seed-outside-development R15), but never of a unit of
        // a managed fund (fund-units R7).
        var instruments = await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.IsActive
                && instrument.ManagedFundId == null
                && db.Tenants.Any(tenant => tenant.Id == instrument.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .OrderBy(instrument => instrument.Symbol)
            .Select(instrument => new
            {
                instrument.Id,
                instrument.Symbol,
                Latest = db.InstrumentPrices
                    .Where(price => price.InstrumentId == instrument.Id)
                    .OrderByDescending(price => price.AsOfDate)
                    .Select(price => new { price.AsOfDate, price.Price, price.Source })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        int priceSeries = 0, priceRows = 0;
        foreach (var instrument in instruments)
        {
            var latest = instrument.Latest is { } row ? new LatestRow(row.AsOfDate, row.Price, row.Source) : (LatestRow?)null;
            var rows = RichSeedMarket.PlanTopUp(settings.Seed, instrument.Symbol, latest, runDay, weekdaysOnly: true, decimals: 2);
            foreach (var (day, price) in rows)
            {
                db.InstrumentPrices.Add(new InstrumentPrice
                {
                    InstrumentId = instrument.Id,
                    Price = price,
                    AsOfDate = day,
                    Source = RichSeedMarket.Source,
                    FetchedAt = now
                });
            }

            priceSeries += rows.Count > 0 ? 1 : 0;
            priceRows += rows.Count;
        }

        // R2: the rates of every directed pair that has a stored row.
        var latestRates = await db.FxRates.AsNoTracking()
            .GroupBy(rate => new { rate.BaseCurrency, rate.QuoteCurrency })
            .Select(pair => pair.OrderByDescending(rate => rate.AsOfDate)
                .Select(rate => new { rate.BaseCurrency, rate.QuoteCurrency, rate.AsOfDate, rate.Rate, rate.Source })
                .First())
            .ToListAsync(cancellationToken);

        int rateSeries = 0, rateRows = 0;
        foreach (var pair in latestRates.OrderBy(pair => pair.BaseCurrency).ThenBy(pair => pair.QuoteCurrency))
        {
            var rows = RichSeedMarket.PlanTopUp(
                settings.Seed, $"{pair.BaseCurrency.Trim()}|{pair.QuoteCurrency.Trim()}",
                new LatestRow(pair.AsOfDate, pair.Rate, pair.Source), runDay, weekdaysOnly: false, decimals: 8);
            foreach (var (day, rate) in rows)
            {
                db.FxRates.Add(new FxRate
                {
                    BaseCurrency = pair.BaseCurrency,
                    QuoteCurrency = pair.QuoteCurrency,
                    Rate = rate,
                    AsOfDate = day,
                    Source = RichSeedMarket.Source,
                    FetchedAt = now
                });
            }

            rateSeries += rows.Count > 0 ? 1 : 0;
            rateRows += rows.Count;
        }

        // R6: all or nothing. One SaveChanges is one database transaction.
        await db.SaveChangesAsync(cancellationToken);
        return new RichSeedTopUpSummary(priceSeries, priceRows, rateSeries, rateRows);
    }
}
