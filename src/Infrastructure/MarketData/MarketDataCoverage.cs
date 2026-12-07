using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;

namespace MyWealthV2.Infrastructure.MarketData;

/// <summary>Market-data-on-demand R11: the stored rows of a range of days whose source is not the rich seed's.</summary>
public sealed class MarketDataCoverage(ApplicationDbContext db) : IMarketDataCoverage
{
    public async Task<IReadOnlySet<string>> PairsWithSourcedRateAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var pairs = await db.FxRates.AsNoTracking()
            .Where(row => row.AsOfDate >= from && row.AsOfDate <= to && row.Source != RichSeedMarket.Source)
            .Select(row => new { row.BaseCurrency, row.QuoteCurrency })
            .Distinct()
            .ToListAsync(cancellationToken);
        return pairs
            .Select(pair => $"{pair.BaseCurrency.Trim().ToUpperInvariant()}|{pair.QuoteCurrency.Trim().ToUpperInvariant()}")
            .ToHashSet(StringComparer.Ordinal);
    }

    public async Task<IReadOnlySet<int>> InstrumentsWithSourcedPriceAsync(
        IReadOnlyCollection<int> instrumentIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var ids = instrumentIds.ToList();
        var sourced = await db.InstrumentPrices.AsNoTracking()
            .Where(row => ids.Contains(row.InstrumentId) && row.AsOfDate >= from && row.AsOfDate <= to && row.Source != RichSeedMarket.Source)
            .Select(row => row.InstrumentId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return sourced.ToHashSet();
    }
}
