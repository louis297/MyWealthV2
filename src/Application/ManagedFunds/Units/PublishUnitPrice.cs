using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>The one writer of a price row of a unit Instrument (docs/features/fund-units.md R7, R24).</summary>
public interface IPublishUnitPrice
{
    /// <summary>R24, R32, R33: stores the <c>Published</c> <paramref name="price"/> with its price row and moves the fund on
    /// to its day, inside the database transaction of the caller and under the lock on the fund.</summary>
    Task PublishAsync(ManagedFund fund, UnitPrice price, CancellationToken cancellationToken);
}

/// <summary>Fund-units R24: the day is final, so the row is inserted once and never updated (market-data-history R4).</summary>
public sealed class PublishUnitPrice(IApplicationDbContext db, IInstrumentPriceStore prices) : IPublishUnitPrice
{
    /// <summary>R24: the source of a price row that the platform worked out.</summary>
    public const string Source = "UnitPrice";

    public async Task PublishAsync(ManagedFund fund, UnitPrice price, CancellationToken cancellationToken)
    {
        if (price.Price is not { } amount || price.PublishedAt is not { } at)
        {
            throw new InvalidOperationException("Only a published unit price has a price row.");
        }

        fund.MarkPriced(price.Date);
        var instrumentId = await db.Instruments.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Id)
            .SingleAsync(cancellationToken);

        // The store saves the record and the fund with the row.
        await prices.UpsertAsync([new InstrumentPriceQuote(instrumentId, amount, price.Date)], at, Source, cancellationToken);
    }
}
