using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Valuations;

/// <summary>The one place a valuation is worked out (account-valuation §7).</summary>
public interface IValueAccount
{
    Task<AccountValuationRead> ForDayAsync(Account account, DateOnly day, CancellationToken cancellationToken);

    /// <summary>
    /// Values a position it is given, of the Account, in <paramref name="currency"/>, with the given basis changes
    /// (tax-year-events §7): the prices as of the position's day, the rates of each quote currency into
    /// <paramref name="currency"/>, then <see cref="AccountValuation.Compute"/>.
    /// </summary>
    Task<AccountValuationRead> ForPositionAsync(
        Account account,
        AccountPosition position,
        string currency,
        IReadOnlyList<BasisChange> basisChanges,
        CancellationToken cancellationToken);
}

/// <summary>A valuation with the Instruments of its lines.</summary>
public sealed record AccountValuationRead(AccountValuation Valuation, IReadOnlyDictionary<int, ValuedInstrument> Instruments);

/// <summary>An Instrument of a valuation line as the item shows it. <paramref name="ManagedFundId"/> is the managed fund it is
/// the unit of, as <see cref="ValueAccount"/> reads it.</summary>
public sealed record ValuedInstrument(int Id, Guid PublicId, string Symbol, string Name, string QuoteCurrency, int? ManagedFundId = null);

/// <summary>
/// Account valuation R9–R12: the position of the day, the stored price of each line and the stored rate of each
/// quote currency as of the day, the decimal places from the catalog, then <see cref="AccountValuation.Compute"/>.
/// Stored rows only; no source is called. A missing rate is passed on as none, never as a number (fx-rates R7).
/// </summary>
public class ValueAccount(
    IApplicationDbContext db,
    IAccountPositions positions,
    IMarketData marketData,
    IFxRate fxRates,
    ICurrencyCatalog currencies) : IValueAccount
{
    public async Task<AccountValuationRead> ForDayAsync(Account account, DateOnly day, CancellationToken cancellationToken)
    {
        var read = await positions.ReadAsync(account, day, cancellationToken);
        return await ForPositionAsync(account, read.Position, account.Currency, read.BasisChanges, cancellationToken);
    }

    public async Task<AccountValuationRead> ForPositionAsync(
        Account account,
        AccountPosition position,
        string currency,
        IReadOnlyList<BasisChange> basisChanges,
        CancellationToken cancellationToken)
    {
        var day = position.Day;
        var ids = position.Lines.Select(line => line.InstrumentId).ToList();
        var instruments = (await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                .Where(instrument => ids.Contains(instrument.Id))
                .Select(instrument => new
                {
                    instrument.Id, instrument.PublicId, instrument.Symbol, instrument.Name, instrument.QuoteCurrency, instrument.ManagedFundId
                })
                .ToListAsync(cancellationToken))
            .ToDictionary(
                row => row.Id,
                row => new ValuedInstrument(row.Id, row.PublicId, row.Symbol, row.Name, Code(row.QuoteCurrency), row.ManagedFundId));

        // R9, R10: the row with the latest AsOfDate on or before the day. Closed-day-market-data R5, R6: for a closed day
        // of the Account's Tenant, among the rows stored before the instant the day is closed since.
        var asOf = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var storedBefore = (await ClosedDayCut.ReadAsync(db, account.TenantId, cancellationToken)).StoredBefore(day);
        var prices = new Dictionary<int, StoredPrice>();
        foreach (var id in ids)
        {
            if (marketData.TryGetPriceDetail(id, asOf, storedBefore) is { } reading)
            {
                prices[id] = new StoredPrice(
                    reading.Price.Amount, Code(reading.Price.Currency), reading.AsOfDate, reading.Source.Trim());
            }
        }

        var target = Code(currency);
        var quotes = instruments.Values.Select(instrument => instrument.QuoteCurrency).Distinct().ToList();
        var rates = new Dictionary<string, StoredRate>();
        foreach (var quote in quotes.Where(quote => quote != target))
        {
            try
            {
                var reading = await fxRates.GetRateDetailAsync(quote, target, asOf, cancellationToken, storedBefore);
                rates[quote] = new StoredRate(reading.Rate, reading.AsOfDate, reading.Source.Trim());
            }
            catch (FxRateNotFoundException)
            {
                // R14: the line is NoRate.
            }
        }

        var decimalPlaces = quotes.Append(target).Distinct().ToDictionary(
            code => code,
            code => currencies.TryGet(code)?.DecimalPlaces
                    ?? throw new InvalidOperationException($"Currency {code} is not in the catalog."));

        var fundUnits = instruments.Values.Where(row => row.ManagedFundId is not null).Select(row => row.Id).ToHashSet();
        var valuation = AccountValuation.Compute(position, target, decimalPlaces, prices, rates, basisChanges, fundUnits);
        return new AccountValuationRead(valuation, instruments);
    }

    private static string Code(string currency) => currency.Trim().ToUpperInvariant();
}
