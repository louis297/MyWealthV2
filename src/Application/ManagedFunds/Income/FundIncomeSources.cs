using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>A holding at the start of a day (fund-income R11): its line in the stored <paramref name="Valuation"/> of the day before,
/// and the line of the fund valuation of that day that named the valuation and folded it.</summary>
internal sealed record HeldAtStart(FundValuationLine Account, StoredValuation Valuation, StoredValuationLine Holding);

/// <summary>
/// The stored rows that the income of one fund on one day reads (docs/features/fund-income.md R8), each read once, with the
/// Instruments they are about. The valuation run makes the lines of the day from them, and the read of the tax settings asks them
/// what the income waits for: there is one rule for both. Reads ignore the tenant filter and name the Tenant themselves.
/// </summary>
internal sealed class FundIncomeSources
{
    private readonly IReadOnlyDictionary<int, Instrument> _instruments;
    private readonly int _taxYear;

    private FundIncomeSources(DateOnly day, FundValuation? before, IReadOnlyList<HeldAtStart> holdings, IReadOnlyDictionary<int, Instrument> instruments)
    {
        (Before, Holdings, _instruments, _taxYear) = (before, holdings, instruments, TaxYear.OfDay(day));
    }

    /// <summary>The fund valuation of the day before, with its lines; none on the start day of the fund.</summary>
    public FundValuation? Before { get; }

    /// <summary>R11: by account and by the order of the stored lines.</summary>
    public IReadOnlyList<HeldAtStart> Holdings { get; }

    /// <summary>R21: the Instruments of the day that nobody has classified for its tax year, by symbol. The income of the fund waits
    /// while there is one.</summary>
    public IReadOnlyList<Instrument> Unclassified =>
        [.. _instruments.Values.Where(row => row.FifTreatmentFor(_taxYear) == FifTreatment.NotClassified).OrderBy(row => row.Symbol, StringComparer.Ordinal)];

    /// <summary>R10: how the FIF rules treat the Instrument in the tax year of the day, as it is now.</summary>
    public FifTreatment TreatmentOf(int instrumentId) => _instruments[instrumentId].FifTreatmentFor(_taxYear);

    /// <summary>The rows of <paramref name="day"/> as they are now.</summary>
    public static async Task<FundIncomeSources> ReadAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var before = await db.FundValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
            .SingleOrDefaultAsync(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date == day.AddDays(-1), cancellationToken);
        var holdings = await HoldingsAsync(db, fund, before, cancellationToken);
        var ids = holdings.Select(row => row.Holding.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking().Include(row => row.FifTreatments)
            .Where(row => row.TenantId == fund.TenantId && ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        return new FundIncomeSources(day, before, holdings, instruments);
    }

    /// <summary>R11: the lines with a quantity above 0 of the stored valuations that the fund valuation of the day before names.</summary>
    private static async Task<List<HeldAtStart>> HoldingsAsync(
        IApplicationDbContext db, ManagedFund fund, FundValuation? before, CancellationToken cancellationToken)
    {
        var accounts = (before?.Lines ?? []).Where(line => line.Kind == FundValuationLineKind.Account)
            .ToDictionary(line => line.StoredValuationId!.Value);
        var ids = accounts.Keys.ToList();
        var valuations = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines.OrderBy(line => line.Id))
            .Where(row => row.TenantId == fund.TenantId && ids.Contains(row.Id))
            .OrderBy(row => row.AccountId)
            .ToListAsync(cancellationToken);
        return
        [
            .. from valuation in valuations
               from holding in valuation.Lines
               where holding.Quantity > 0m
               select new HeldAtStart(accounts[valuation.Id], valuation, holding)
        ];
    }
}
