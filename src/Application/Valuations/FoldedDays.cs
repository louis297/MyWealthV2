using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Valuations;

/// <summary>One day of a range of folded days (valuation-history R5–R11).</summary>
/// <param name="Fold">The fold of the day: one line per currency with a stored total, and their folded total.</param>
/// <param name="Total">The folded total rounded to the decimal places of the reporting currency.</param>
/// <param name="Complete">No expected account missing or incomplete, and every currency folded (R7).</param>
/// <param name="Accounts">The number of accounts expected on the day (R6).</param>
public sealed record FoldedDay(
    DateOnly Date,
    FoldedTotal Fold,
    decimal Total,
    bool Complete,
    int Accounts,
    int IncompleteAccounts,
    int MissingAccounts);

/// <summary>The folded days of a set of Custodial accounts from one day to another, and the rate rows they used.</summary>
public sealed class FoldedDayRange
{
    private readonly IReadOnlyDictionary<string, FoldedDays.RateRows> rateRows;
    private readonly IReadOnlyDictionary<DateOnly, DateTimeOffset?> cuts;
    private readonly IReadOnlyDictionary<DateOnly, FoldedDay> byDay;

    internal FoldedDayRange(
        string reportingCurrency,
        int decimalPlaces,
        IReadOnlyList<FoldedDay> days,
        IReadOnlyDictionary<string, FoldedDays.RateRows> rateRows,
        IReadOnlyDictionary<DateOnly, DateTimeOffset?> cuts)
    {
        ReportingCurrency = reportingCurrency;
        DecimalPlaces = decimalPlaces;
        Days = days;
        this.rateRows = rateRows;
        this.cuts = cuts;
        byDay = days.ToDictionary(day => day.Date);
    }

    public string ReportingCurrency { get; }

    public int DecimalPlaces { get; }

    /// <summary>Every day of the range, oldest first.</summary>
    public IReadOnlyList<FoldedDay> Days { get; }

    public FoldedDay this[DateOnly day] => byDay[day];

    /// <summary>
    /// The fold line of <paramref name="currency"/> on <paramref name="day"/>: the line of the day's fold, or, for a
    /// currency with no stored total that day, a line of a total of 0 folded with the row the day would use
    /// (customer-performance R12).
    /// </summary>
    public FoldLine LineOn(DateOnly day, string currency)
    {
        var code = currency.Trim().ToUpperInvariant();
        if (byDay[day].Fold.Lines.FirstOrDefault(line => line.Currency == code) is { } line)
        {
            return line;
        }

        var rates = new Dictionary<string, StoredRate>();
        if (rateRows.TryGetValue(code, out var rows) && rows.On(day, cuts[day]) is { } rate)
        {
            rates[code] = rate;
        }

        return FxFold.Compute(new Dictionary<string, decimal> { [code] = 0m }, ReportingCurrency, DecimalPlaces, rates, day).Lines.Single();
    }
}

/// <summary>The fold of a range of days of a set of Custodial accounts (valuation-history R5–R11).</summary>
public interface IFoldedDays
{
    /// <param name="tenant">The Tenant of the accounts; its reporting currency is the currency of the fold.</param>
    /// <param name="accounts">The Custodial accounts whose stored valuations are folded, whatever their status.</param>
    /// <param name="otherCurrencies">The currencies, beside those of the accounts, that <see cref="FoldedDayRange.LineOn"/> is asked
    /// for (fund-charges R32). They are in no fold.</param>
    Task<FoldedDayRange> ReadAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly start, DateOnly end, CancellationToken cancellationToken,
        IReadOnlyCollection<string>? otherCurrencies = null);
}

/// <summary>
/// Valuation-history R5–R11 for a given set of Custodial accounts: per day the sum of the stored totals per currency,
/// the number of accounts expected, stored incomplete and missing, and the FX fold with the stored row of each other
/// currency, read once per pair; a closed day of the Tenant folds with the rows stored before it was closed
/// (closed-day-market-data R7 c). It names the Tenant itself and reads no current user, so that a <c>worker</c> job
/// can call it.
/// </summary>
public class FoldedDays(IApplicationDbContext db, ICurrencyCatalog currencies, IFxRate fxRates) : IFoldedDays
{
    public async Task<FoldedDayRange> ReadAsync(
        Tenant tenant, IQueryable<Account> accounts, DateOnly start, DateOnly end, CancellationToken cancellationToken,
        IReadOnlyCollection<string>? otherCurrencies = null)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(accounts);
        var tenantId = tenant.Id;
        var reportingCurrency = tenant.ReportingCurrency.Trim();
        var decimalPlaces = Places(reportingCurrency);

        // R6: the days each account is expected on.
        var rows = await accounts.AsNoTracking()
            .Select(account => new { account.Id, account.Created, account.Status, account.Currency })
            .ToListAsync(cancellationToken);
        var closedIds = rows.Where(account => account.Status == AccountStatus.Closed).Select(account => account.Id).ToList();
        var closures = await ValuationDays.LastClosuresAsync(db, tenantId, closedIds, cancellationToken);
        var spans = rows
            .Select(account => (
                First: ValuationDays.FirstDay(account.Created),
                Last: ValuationDays.LastDay(account.Status, closures.GetValueOrDefault(account.Id))))
            .ToList();

        // R5: per day and currency, the sum of the stored totals, with the number stored and incomplete.
        var sums = await (
            from row in db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            join account in accounts on row.AccountId equals account.Id
            where row.TenantId == tenantId && row.Date >= start && row.Date <= end
            group row by new { row.Date, row.Currency }
            into grouped
            select new
            {
                grouped.Key.Date,
                grouped.Key.Currency,
                Total = grouped.Sum(row => row.Total),
                Stored = grouped.Count(),
                Incomplete = grouped.Count(row => !row.Complete)
            }).ToListAsync(cancellationToken);
        var byDay = sums.ToLookup(row => row.Date);

        // Closed-day-market-data R7 c: a closed day of the Tenant folds with the rate rows stored before it was closed.
        var cut = await ClosedDayCut.ReadAsync(db, tenantId, cancellationToken);
        var cuts = new Dictionary<DateOnly, DateTimeOffset?>();
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            cuts[day] = cut.StoredBefore(day);
        }

        // R10: the rows of each other currency into the reporting currency, read once per pair: the currencies stored,
        // and those of the accounts, so that a leg of a day with no stored total in its currency can be folded too.
        var rateRows = new Dictionary<string, RateRows>();
        var codes = sums.Select(row => row.Currency.Trim())
            .Concat(rows.Select(account => account.Currency.Trim().ToUpperInvariant()))
            .Concat(otherCurrencies ?? [])
            .Where(code => code != reportingCurrency)
            .Distinct();
        foreach (var currency in codes)
        {
            rateRows[currency] = await RateRowsAsync(
                currency, reportingCurrency, start, end, cuts.Values.OfType<DateTimeOffset>().Distinct().ToList(), cancellationToken);
        }

        var days = new List<FoldedDay>();
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            var stored = byDay[day].ToList();
            var expected = spans.Count(span => ValuationDays.IsExpected(day, span.First, span.Last));
            var incomplete = stored.Sum(row => row.Incomplete);
            var missing = Math.Max(0, expected - stored.Sum(row => row.Stored));
            var totals = stored
                .GroupBy(row => row.Currency.Trim())
                .ToDictionary(group => group.Key, group => group.Sum(row => row.Total));
            var rates = new Dictionary<string, StoredRate>();
            foreach (var currency in totals.Keys.Where(rateRows.ContainsKey))
            {
                if (rateRows[currency].On(day, cuts[day]) is { } rate)
                {
                    rates[currency] = rate;
                }
            }

            var folded = FxFold.Compute(totals, reportingCurrency, decimalPlaces, rates, day);
            days.Add(new FoldedDay(
                day,
                folded,
                decimal.Round(folded.Total, decimalPlaces, MidpointRounding.AwayFromZero),
                missing == 0 && incomplete == 0 && folded.Complete,
                expected,
                incomplete,
                missing));
        }

        return new FoldedDayRange(reportingCurrency, decimalPlaces, days, rateRows, cuts);
    }

    private int Places(string currency) =>
        currencies.TryGet(currency)?.DecimalPlaces
        ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");

    /// <summary>
    /// The rows of the pair dated from the age limit before <paramref name="start"/> to <paramref name="end"/>, and the
    /// latest row before them, so that a day before the first listed row still finds a row past the age limit
    /// (<c>StaleRate</c>) rather than none (<c>NoRate</c>). The row before them is read once more for each instant in
    /// <paramref name="cuts"/>, the instants the closed days of the range are closed since (closed-day-market-data R5).
    /// </summary>
    private async Task<RateRows> RateRowsAsync(
        string currency,
        string reportingCurrency,
        DateOnly start,
        DateOnly end,
        IReadOnlyList<DateTimeOffset> cuts,
        CancellationToken cancellationToken)
    {
        var windowStart = start.AddDays(-ValuationRules.MaxAgeDays);
        var listed = await fxRates.ListRatesAsync(
            currency, reportingCurrency, windowStart, end, 1, end.DayNumber - windowStart.DayNumber + 1, cancellationToken);
        var dayBefore = new DateTimeOffset(windowStart.AddDays(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var before = await BeforeAsync(null);
        var beforeByCut = new Dictionary<DateTimeOffset, StoredRate?>();
        foreach (var cut in cuts)
        {
            beforeByCut[cut] = await BeforeAsync(cut);
        }

        var rows = listed.Items
            .Select(row => new ListedRate(new StoredRate(row.Rate, row.AsOfDate, row.Source.Trim()), row.FetchedAt))
            .OrderBy(row => row.Rate.AsOfDate)
            .ToList();
        return new RateRows(rows, before, beforeByCut);

        async Task<StoredRate?> BeforeAsync(DateTimeOffset? storedBefore)
        {
            try
            {
                var reading = await fxRates.GetRateDetailAsync(currency, reportingCurrency, dayBefore, cancellationToken, storedBefore);
                return new StoredRate(reading.Rate, reading.AsOfDate, reading.Source.Trim());
            }
            catch (FxRateNotFoundException)
            {
                // R10: no row before the window; a day with no listed row is NoRate.
                return null;
            }
        }
    }

    internal sealed record ListedRate(StoredRate Rate, DateTimeOffset FetchedAt);

    /// <summary>
    /// The rows of one pair, oldest first, and the latest row before them. A closed day takes only the rows stored before
    /// the instant it is closed since (closed-day-market-data R5).
    /// </summary>
    internal sealed record RateRows(
        IReadOnlyList<ListedRate> Rows,
        StoredRate? Before,
        IReadOnlyDictionary<DateTimeOffset, StoredRate?> BeforeByCut)
    {
        public StoredRate? On(DateOnly day, DateTimeOffset? storedBefore) =>
            storedBefore is { } cut
                ? Rows.LastOrDefault(row => row.Rate.AsOfDate <= day && row.FetchedAt < cut)?.Rate ?? BeforeByCut[cut]
                : Rows.LastOrDefault(row => row.Rate.AsOfDate <= day)?.Rate ?? Before;
    }
}
