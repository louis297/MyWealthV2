using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.NetWorth;

/// <summary>The FX fold of one net-worth read: the rate rows into the Tenant's reporting currency, read once at the
/// platform's UTC date (valuation-history R14; net-worth-breakdown-fold R3), and the fold of the top-level
/// <c>net</c>, of each breakdown entry and of each top holding with those rows (net-worth-breakdown-fold R4–R9).</summary>
internal sealed class NetWorthFold
{
    private readonly ICurrencyCatalog _currencies;
    private readonly IReadOnlyDictionary<string, StoredRate> _rates;
    private readonly string _reportingCurrency;
    private readonly DateOnly _today;

    private NetWorthFold(ICurrencyCatalog currencies, IReadOnlyDictionary<string, StoredRate> rates, string reportingCurrency, DateOnly today)
    {
        _currencies = currencies;
        _rates = rates;
        _reportingCurrency = reportingCurrency;
        _today = today;
    }

    /// <summary>Reads the row of each currency other than the reporting currency once, for the whole read.</summary>
    public static async Task<NetWorthFold> ReadRatesAsync(
        IFxRate fxRates,
        ICurrencyCatalog currencies,
        IEnumerable<string> currencyCodes,
        string reportingCurrency,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var asOf = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var rates = new Dictionary<string, StoredRate>();
        foreach (var currency in currencyCodes.Distinct().Where(code => code != reportingCurrency))
        {
            try
            {
                var reading = await fxRates.GetRateDetailAsync(currency, reportingCurrency, asOf, cancellationToken);
                rates[currency] = new StoredRate(reading.Rate, reading.AsOfDate, reading.Source.Trim());
            }
            catch (FxRateNotFoundException)
            {
                // Valuation-history R10: the line is NoRate; the read does not fail (fx-rates R7).
            }
        }

        return new NetWorthFold(currencies, rates, reportingCurrency, today);
    }

    /// <summary>The <c>net</c> of each currency folded into the reporting currency with the rows of the read.</summary>
    public FoldedTotalDto Fold(IReadOnlyList<NetWorthCurrencyDto> totals)
    {
        var amounts = totals.ToDictionary(row => row.Currency, row => row.Net);
        var folded = FxFold.Compute(amounts, _reportingCurrency, Places(_reportingCurrency), _rates, _today);
        return new FoldedTotalDto(
            folded.Currency,
            decimal.Round(folded.Total, Places(_reportingCurrency), MidpointRounding.AwayFromZero),
            folded.Complete,
            folded.Lines.Select(line => FoldLineDto.From(line, Places, _reportingCurrency)).ToList());
    }

    /// <summary>Net-worth-breakdown-fold R8, R9: the fold line of a holding's market value in its own currency.</summary>
    public HoldingFoldDto FoldHolding(string currency, decimal marketValue)
    {
        var line = FoldLineDto.From(
            FxFold.Compute(new Dictionary<string, decimal> { [currency] = marketValue }, _reportingCurrency, Places(_reportingCurrency), _rates, _today)
                .Lines.Single(),
            Places,
            _reportingCurrency);
        return new HoldingFoldDto(line.Status, line.Fx, line.Value);
    }

    private int Places(string code) => _currencies.TryGet(code)?.DecimalPlaces
                                       ?? throw new InvalidOperationException($"Currency {code} is not in the catalog.");
}
