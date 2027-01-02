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

/// <summary>An entitlement of a fund account that is counted on a day (fund-income R12), with its dividend and the currency it is paid
/// in.</summary>
internal sealed record DividendOfDay(CorporateActionEntitlement Entitlement, CorporateAction Dividend, string Currency);

/// <summary>
/// The stored rows that the income of one fund on one day reads (docs/features/fund-income.md R8), each read once, with the
/// Instruments they are about. The valuation run makes the lines of the day from them, and the read of the tax settings asks them
/// what the income waits for: there is one rule for both. Reads ignore the tenant filter and name the Tenant themselves.
/// </summary>
internal sealed class FundIncomeSources
{
    private int _taxYear;
    private Dictionary<int, Instrument> _instruments = [];

    private FundIncomeSources()
    {
    }

    /// <summary>The fund valuation of the day, without its lines.</summary>
    public FundValuation Valuation { get; private init; } = null!;

    /// <summary>The fund valuation of the day before, with its lines; none on the start day of the fund.</summary>
    public FundValuation? Before { get; private init; }

    /// <summary>R11: by account and by the order of the stored lines.</summary>
    public List<HeldAtStart> Holdings { get; private init; } = [];

    /// <summary>R12: in the order in which they were stored.</summary>
    public List<DividendOfDay> Dividends { get; private init; } = [];

    /// <summary>R13, R14: the <c>Interest</c> and the <c>Sell</c> Transactions of the day with their legs, by the time they were
    /// booked.</summary>
    public List<Transaction> Transactions { get; private init; } = [];

    /// <summary>R15: the accrual rows of the day, the management fee before the expenses.</summary>
    public List<FundChargeAccrual> Charges { get; private init; } = [];

    /// <summary>R21: the Instruments of the day that nobody has classified for its tax year, by symbol. The income of the fund waits
    /// while there is one.</summary>
    public List<Instrument> Unclassified =>
        [.. _instruments.Values.Where(row => row.FifTreatmentFor(_taxYear) == FifTreatment.NotClassified).OrderBy(row => row.Symbol, StringComparer.Ordinal)];

    /// <summary>R10: how the FIF rules treat the Instrument in the tax year of the day, as it is now.</summary>
    public FifTreatment TreatmentOf(int instrumentId) => _instruments[instrumentId].FifTreatmentFor(_taxYear);

    /// <summary>The rows of <paramref name="day"/>, a valued day of a fund with <paramref name="settings"/>, as they are now.</summary>
    public static async Task<FundIncomeSources> ReadAsync(
        IApplicationDbContext db, ManagedFund fund, FundTaxSettings settings, DateOnly day, CancellationToken cancellationToken)
    {
        var valuations = db.FundValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);
        var valuation = await valuations.SingleAsync(row => row.Date == day, cancellationToken);
        var before = await valuations.Include(row => row.Lines).SingleOrDefaultAsync(row => row.Date == day.AddDays(-1), cancellationToken);
        var sources = new FundIncomeSources
        {
            Valuation = valuation,
            Before = before,
            Holdings = await HoldingsAsync(db, fund, before, cancellationToken),
            Dividends = await DividendsAsync(db, fund, settings, valuation, cancellationToken),
            Transactions = await TransactionsAsync(db, fund, day, cancellationToken),
            Charges = await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date == day)
                .OrderBy(row => row.Kind).ThenBy(row => row.Id)
                .ToListAsync(cancellationToken)
        };
        List<int> ids =
        [
            .. sources.Holdings.Select(row => row.Holding.InstrumentId),
            .. sources.Dividends.Select(row => row.Dividend.InstrumentId)
        ];
        ids.AddRange(sources.Transactions.SelectMany(row => row.SecurityLegs).Select(leg => leg.InstrumentId));
        sources._taxYear = TaxYear.OfDay(day);
        sources._instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking().Include(row => row.FifTreatments)
            .Where(row => row.TenantId == fund.TenantId && ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        return sources;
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

    /// <summary>R12: the entitlements that no day has counted, to a dividend that has gone ex since the first day of income and that was
    /// effective when the fund valuation of the day was stored. The days are taken in order, so this is the first day that could
    /// count each. No day follows the last PIE day, so that day counts also one that became effective later.</summary>
    private static async Task<List<DividendOfDay>> DividendsAsync(
        IApplicationDbContext db, ManagedFund fund, FundTaxSettings settings, FundValuation valuation, CancellationToken cancellationToken)
    {
        var rows = await UncountedAsync(db, fund, settings, valuation.Date, cancellationToken);
        return valuation.Date == settings.MultiRatePieTo ? rows : [.. rows.Where(row => row.Dividend.EffectiveAt <= valuation.ValuedAt)];
    }

    /// <summary>R12: the entitlements of the fund's accounts that no day has counted, to a dividend with an ex day from the first day of
    /// income through <paramref name="through"/>, in the order in which they were stored. One that is not applied is none of them.</summary>
    private static async Task<List<DividendOfDay>> UncountedAsync(
        IApplicationDbContext db, ManagedFund fund, FundTaxSettings settings, DateOnly through, CancellationToken cancellationToken)
    {
        var rows = await (
                from entitlement in db.CorporateActionEntitlements.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters() on entitlement.AccountId equals account.Id
                join action in db.CorporateActions.IgnoreQueryFilters().AsNoTracking() on entitlement.CorporateActionId equals action.Id
                join instrument in db.Instruments.IgnoreQueryFilters() on action.InstrumentId equals instrument.Id
                where entitlement.TenantId == fund.TenantId && account.TenantId == fund.TenantId && account.ManagedFundId == fund.Id
                      && action.Kind == CorporateActionKind.Dividend && action.EffectiveAt != null
                      && entitlement.Status != EntitlementStatus.NotApplied
                      && !db.FundIncomeLines.IgnoreQueryFilters().Any(line => line.CorporateActionEntitlementId == entitlement.Id)
                orderby entitlement.Id
                select new { entitlement, action, instrument.QuoteCurrency })
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Where(row => FundValuationRules.ExDay(row.action) is var exDay && exDay >= settings.MultiRatePieFrom && exDay <= through)
                .Select(row => new DividendOfDay(row.entitlement, row.action, row.QuoteCurrency))
        ];
    }

    /// <summary>R13, R14: those booked on the day on an account of the fund that are not reversed now.</summary>
    private static async Task<List<Transaction>> TransactionsAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var (start, end) = (LedgerDay.End(day.AddDays(-1)), LedgerDay.End(day));
        var accounts = await db.Accounts.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking().Include(row => row.CashLegs).Include(row => row.SecurityLegs)
            .Where(row => row.TenantId == fund.TenantId && (row.Type == TransactionType.Interest || row.Type == TransactionType.Sell)
                          && row.BookedAt >= start && row.BookedAt < end && row.ReversedByTransactionId == null
                          && row.CashLegs.Any(leg => accounts.Contains(leg.AccountId)))
            .OrderBy(row => row.BookedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
    }
}
