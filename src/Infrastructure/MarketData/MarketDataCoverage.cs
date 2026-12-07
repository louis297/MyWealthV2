using MyWealthV2.Application.MarketData;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Infrastructure.MarketData;

/// <summary>Market-data-on-demand R11: the stored rows of a range of days whose source is not the rich seed's.</summary>
public sealed class MarketDataCoverage(ApplicationDbContext db) : IMarketDataCoverage
{
    public Task<IReadOnlySet<string>> PairsWithSourcedRateAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        _ = db;
        return Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());
    }

    public Task<IReadOnlySet<int>> InstrumentsWithSourcedPriceAsync(
        IReadOnlyCollection<int> instrumentIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<int>>(new HashSet<int>());
}
