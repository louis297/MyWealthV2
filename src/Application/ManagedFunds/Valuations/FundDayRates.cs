using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>The rate rows into the base currency of a fund as of one day, each read once, so that one row serves every figure in its
/// currency (fund-valuation R12, fund-income R17). A rate row that was stored after <paramref name="storedBefore"/> is left
/// out.</summary>
internal sealed class FundDayRates(IFxRate fxRates, string baseCurrency, DateOnly day, DateTimeOffset? storedBefore)
{
    private readonly Dictionary<string, StoredRate?> _rows = [];

    /// <summary>For <paramref name="day"/>; a rate row that was stored after the day was closed is left out (closed-day-market-data
    /// R5).</summary>
    public static async Task<FundDayRates> OfAsync(
        IApplicationDbContext db, IFxRate fxRates, ManagedFund fund, DateOnly day, CancellationToken cancellationToken) =>
        new(fxRates, fund.BaseCurrency, day, (await ClosedDayCut.ReadAsync(db, fund.TenantId, cancellationToken)).StoredBefore(day));

    /// <summary>The row of <paramref name="currency"/>; none when there is no row, and for the base currency itself, which needs
    /// none.</summary>
    public async Task<StoredRate?> ReadAsync(string currency, CancellationToken cancellationToken)
    {
        var (from, to) = (Code(currency), Code(baseCurrency));
        if (from == to)
        {
            return null;
        }

        if (_rows.TryGetValue(from, out var known))
        {
            return known;
        }

        try
        {
            var asOf = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            var reading = await fxRates.GetRateDetailAsync(from, to, asOf, cancellationToken, storedBefore);
            return _rows[from] = new StoredRate(reading.Rate, reading.AsOfDate, reading.Source.Trim());
        }
        catch (FxRateNotFoundException)
        {
            return _rows[from] = null;
        }
    }

    private static string Code(string currency) => currency.Trim().ToUpperInvariant();
}
