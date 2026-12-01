using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.MarketData;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;

namespace MyWealthV2.Infrastructure.MarketData;

public sealed class InstrumentPriceStore(ApplicationDbContext db, TimeProvider time) : IInstrumentPriceStore, IMarketData
{
    public const string SourceName = "EODHD";

    public Money? TryGetPrice(int instrumentId, DateTimeOffset? asOf = null) =>
        TryGetPriceDetail(instrumentId, asOf)?.Price;

    public InstrumentPriceReading? TryGetPriceDetail(int instrumentId, DateTimeOffset? asOf = null, DateTimeOffset? storedBefore = null)
    {
        var date = asOf is null
            ? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime)
            : DateOnly.FromDateTime(asOf.Value.UtcDateTime);
        var rows = db.InstrumentPrices.AsNoTracking()
            .Where(price => price.InstrumentId == instrumentId && price.AsOfDate <= date);
        if (storedBefore is { } cut)
        {
            rows = rows.Where(price => price.FetchedAt < cut);
        }

        var row = rows
            .OrderByDescending(price => price.AsOfDate)
            .Select(price => new { price.Price, price.AsOfDate, price.Source })
            .FirstOrDefault();
        if (row is null)
        {
            return null;
        }

        var quote = db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(instrument => instrument.Id == instrumentId)
            .Select(instrument => instrument.QuoteCurrency)
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(quote))
        {
            return null;
        }

        return new InstrumentPriceReading(Money.Create(row.Price, quote), row.AsOfDate, row.Source);
    }

    public async Task<PagedList<StoredInstrumentPrice>> ListPricesAsync(
        int instrumentId,
        DateOnly? from,
        DateOnly? to,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = db.InstrumentPrices.AsNoTracking().Where(row => row.InstrumentId == instrumentId);
        if (from is { } first)
        {
            query = query.Where(row => row.AsOfDate >= first);
        }

        if (to is { } last)
        {
            query = query.Where(row => row.AsOfDate <= last);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(row => row.AsOfDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(row => new StoredInstrumentPrice(row.AsOfDate, row.Price, row.Source, row.FetchedAt))
            .ToListAsync(cancellationToken);
        return new PagedList<StoredInstrumentPrice> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public Task UpsertAsync(
        IReadOnlyList<InstrumentPriceQuote> quotes,
        DateTimeOffset fetchedAt,
        CancellationToken cancellationToken = default) =>
        UpsertAsync(quotes, fetchedAt, SourceName, cancellationToken);

    public async Task UpsertAsync(
        IReadOnlyList<InstrumentPriceQuote> quotes,
        DateTimeOffset fetchedAt,
        string source,
        CancellationToken cancellationToken = default)
    {
        if (quotes.Count == 0)
        {
            return;
        }

        var ids = quotes.Select(quote => quote.InstrumentId).Distinct().ToList();
        var existing = await db.InstrumentPrices
            .Where(row => ids.Contains(row.InstrumentId))
            .ToListAsync(cancellationToken);

        // Market data history R4–R6: a final row is never updated; a missing one may still be inserted.
        var today = DateOnly.FromDateTime(fetchedAt.UtcDateTime);
        var stored = existing.Select(row => (row.InstrumentId, row.AsOfDate)).ToHashSet();
        quotes = quotes
            .Where(quote => !stored.Contains((quote.InstrumentId, quote.AsOfDate))
                            || !MarketDataRow.IsFinal(quote.AsOfDate, today))
            .ToList();
        var rows = existing
            .Select(row => new InstrumentPriceRow(row.InstrumentId, row.Price, row.AsOfDate, row.FetchedAt))
            .ToList();
        foreach (var quote in quotes)
        {
            rows = InstrumentPriceBook.Upsert(
                rows, quote.InstrumentId, quote.Price, quote.AsOfDate, fetchedAt).ToList();
        }

        var quoted = quotes.Select(quote => (quote.InstrumentId, quote.AsOfDate)).ToHashSet();
        foreach (var row in rows)
        {
            var entity = existing.SingleOrDefault(candidate =>
                candidate.InstrumentId == row.InstrumentId && candidate.AsOfDate == row.AsOfDate);
            if (!quoted.Contains((row.InstrumentId, row.AsOfDate)))
            {
                // A row this run did not quote keeps its own source.
                continue;
            }

            if (entity is null)
            {
                entity = new InstrumentPrice
                {
                    InstrumentId = row.InstrumentId,
                    AsOfDate = row.AsOfDate
                };
                db.InstrumentPrices.Add(entity);
                existing.Add(entity);
            }

            entity.Price = row.Price;
            entity.Source = source;
            entity.FetchedAt = row.FetchedAt;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> HasAsOfDateForEveryActiveInstrumentAsync(
        IReadOnlyList<int> instrumentIds,
        DateOnly asOf,
        CancellationToken cancellationToken = default)
    {
        var ids = instrumentIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return true;
        }

        var stored = await db.InstrumentPrices.AsNoTracking()
            .Where(row => row.AsOfDate == asOf && ids.Contains(row.InstrumentId))
            .Select(row => row.InstrumentId)
            .Distinct()
            .CountAsync(cancellationToken);
        return stored == ids.Count;
    }

    public async Task<DateOnly?> LatestDateAsync(int instrumentId, DateOnly onOrBefore, CancellationToken cancellationToken = default) =>
        await db.InstrumentPrices.AsNoTracking()
            .Where(row => row.InstrumentId == instrumentId && row.AsOfDate <= onOrBefore)
            .OrderByDescending(row => row.AsOfDate)
            .Select(row => (DateOnly?)row.AsOfDate)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HasPriceFromAsync(int instrumentId, DateOnly from, CancellationToken cancellationToken = default) =>
        db.InstrumentPrices.AsNoTracking().AnyAsync(row => row.InstrumentId == instrumentId && row.AsOfDate >= from, cancellationToken);
}
