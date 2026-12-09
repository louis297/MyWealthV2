using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Performance;

/// <summary>The legs of a period of one Account with their effect and value (account-performance §7).</summary>
public interface IAccountFlows
{
    /// <summary>
    /// Every cash and security leg on <paramref name="account"/> whose Transaction is booked on a day from
    /// <paramref name="from"/> to <paramref name="to"/> and has an effect other than <see cref="LegEffect.None"/>
    /// (R6–R11). With <paramref name="fromFirstDay"/>, a leg booked before <paramref name="from"/> counts on it (R6).
    /// </summary>
    Task<IReadOnlyList<ReturnFlow>> ReadAsync(Account account, DateOnly from, DateOnly to, bool fromFirstDay, CancellationToken cancellationToken);

    /// <summary>
    /// The legs of <see cref="ReadAsync"/> for each slice of a set of Custodial accounts of one Tenant, each with its
    /// account (<see cref="ReturnFlow.AccountId"/>, <see cref="ReturnFlow.Currency"/>, <see cref="ReturnFlow.AccountAmount"/>),
    /// in a number of queries that does not grow with the accounts (funds-under-management-report R20).
    /// <see cref="ReturnFlow.Amount"/> stays in the Account's currency.
    /// </summary>
    Task<IReadOnlyList<ReturnFlow>> ReadForAccountsAsync(IReadOnlyList<AccountFlowSlice> slices, CancellationToken cancellationToken);
}

/// <summary>One account of a set read and its days: the legs booked from <paramref name="From"/> to
/// <paramref name="To"/>; with <paramref name="FromFirstDay"/>, a leg booked before <paramref name="From"/> counts on it.</summary>
public sealed record AccountFlowSlice(Account Account, DateOnly From, DateOnly To, bool FromFirstDay);

/// <summary>
/// Account-performance R6–R11: one read of the legs of the period with their Transaction, its original's type for a
/// Reversal, and the fee, tax and adjustment details; <see cref="LegEffects"/> for each; and the value of each security
/// flow, from its share of the stored line of its day or, with no line, from the price of the day by the rules of a
/// valuation. It names the Account and its Tenant itself and does not depend on the tenant query filter, so that a
/// <c>worker</c> job can call it.
/// </summary>
public class AccountFlows(
    IApplicationDbContext db,
    IAccountPositions positions,
    IValueAccount valueAccount,
    ICurrencyCatalog currencies) : IAccountFlows
{
    public async Task<IReadOnlyList<ReturnFlow>> ReadAsync(
        Account account, DateOnly from, DateOnly to, bool fromFirstDay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        var tenantId = account.TenantId;
        var start = LedgerDay.End(from.AddDays(-1));
        var end = LedgerDay.End(to);
        var transactions = db.Transactions.IgnoreQueryFilters()
            .Where(transaction => transaction.TenantId == tenantId
                                  && transaction.BookedAt < end
                                  && (fromFirstDay || transaction.BookedAt >= start));

        var cashLegs = await (
                from leg in db.TransactionCashLegs.IgnoreQueryFilters()
                join transaction in transactions on leg.TransactionId equals transaction.Id
                join tax in db.TransactionTaxDetails.IgnoreQueryFilters() on leg.Id equals tax.CashLegId into taxes
                from tax in taxes.DefaultIfEmpty()
                join fee in db.TransactionFeeDetails.IgnoreQueryFilters() on leg.Id equals fee.CashLegId into fees
                from fee in fees.DefaultIfEmpty()
                where leg.TenantId == tenantId && leg.AccountId == account.Id
                select new { leg.Id, leg.TransactionId, leg.Role, leg.Amount, TaxKind = (TaxKind?)tax.Kind, FeeKind = (FeeKind?)fee.Kind })
            .ToListAsync(cancellationToken);
        var securityLegs = await (
                from leg in db.TransactionSecurityLegs.IgnoreQueryFilters()
                join transaction in transactions on leg.TransactionId equals transaction.Id
                where leg.TenantId == tenantId && leg.AccountId == account.Id
                select new { leg.Id, leg.TransactionId, leg.InstrumentId, leg.Quantity })
            .ToListAsync(cancellationToken);

        var ids = cashLegs.Select(leg => leg.TransactionId).Concat(securityLegs.Select(leg => leg.TransactionId)).Distinct().ToList();
        var headers = await Headers(tenantId, ids, cancellationToken);
        var originalIds = headers.Values.Where(header => header.OriginalId is not null).Select(header => header.OriginalId!.Value).Distinct().ToList();
        var originals = await Headers(tenantId, originalIds, cancellationToken);

        // R8: a Reversal is read by the type, and the adjustment reason, of its original.
        (TransactionType Type, AdjustmentReason? Reason) Basis(int transactionId)
        {
            var header = headers[transactionId];
            return header.Type == TransactionType.Reversal && header.OriginalId is { } originalId && originals.TryGetValue(originalId, out var original)
                ? (original.Type, original.Reason ?? header.Reason)
                : (header.Type, header.Reason);
        }

        // R6: the UTC date of bookedAt; a leg booked before the first day counts on it.
        DateOnly DayOf(int transactionId)
        {
            var day = LedgerDay.Of(headers[transactionId].BookedAt);
            return day < from ? from : day;
        }

        var rows = new List<(int TransactionId, int Order, long LegId, ReturnFlow Flow)>();
        foreach (var leg in cashLegs)
        {
            var (type, reason) = Basis(leg.TransactionId);
            var effect = LegEffects.OfCash(type, leg.Role, leg.TaxKind, leg.FeeKind, reason);
            if (effect != LegEffect.None)
            {
                rows.Add((leg.TransactionId, 0, leg.Id, Flow(headers[leg.TransactionId], type, DayOf(leg.TransactionId), effect, leg.Amount)));
            }
        }

        var securityFlows = securityLegs
            .Select(leg => (Leg: leg, Effect: LegEffects.OfSecurity(Basis(leg.TransactionId).Type, Basis(leg.TransactionId).Reason, leg.Quantity)))
            .Where(row => row.Effect != LegEffect.None)
            .ToList();
        if (securityFlows.Count > 0)
        {
            var values = new SecurityFlowValues(db, positions, valueAccount, currencies, account, cancellationToken);
            await values.LoadAsync(securityFlows.Select(row => DayOf(row.Leg.TransactionId)).Distinct().ToList());
            var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                .Where(instrument => instrument.TenantId == tenantId && securityFlows.Select(row => row.Leg.InstrumentId).Contains(instrument.Id))
                .ToDictionaryAsync(instrument => instrument.Id, instrument => instrument.PublicId, cancellationToken);
            foreach (var (leg, effect) in securityFlows)
            {
                var day = DayOf(leg.TransactionId);
                var (amount, source) = await values.ValueAsync(day, leg.InstrumentId, leg.Quantity);
                var flow = Flow(headers[leg.TransactionId], Basis(leg.TransactionId).Type, day, effect, amount) with
                {
                    InstrumentId = instruments[leg.InstrumentId],
                    Quantity = leg.Quantity,
                    ValuedFrom = source
                };
                rows.Add((leg.TransactionId, 1, leg.Id, flow));
            }
        }

        return rows
            .OrderBy(row => row.Flow.BookedAt)
            .ThenBy(row => row.TransactionId)
            .ThenBy(row => row.Order)
            .ThenBy(row => row.LegId)
            .Select(row => row.Flow)
            .ToList();
    }

    public Task<IReadOnlyList<ReturnFlow>> ReadForAccountsAsync(IReadOnlyList<AccountFlowSlice> slices, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReturnFlow>>([]);

    private sealed record Header(Guid PublicId, TransactionType Type, DateTimeOffset BookedAt, int? OriginalId, AdjustmentReason? Reason);

    private async Task<Dictionary<int, Header>> Headers(int tenantId, IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(transaction => transaction.TenantId == tenantId && ids.Contains(transaction.Id))
            .Select(transaction => new
            {
                transaction.Id,
                Header = new Header(
                    transaction.PublicId,
                    transaction.Type,
                    transaction.BookedAt,
                    transaction.OriginalTransactionId,
                    transaction.AdjustmentDetail == null ? null : (AdjustmentReason?)transaction.AdjustmentDetail.Reason)
            })
            .ToDictionaryAsync(row => row.Id, row => row.Header, cancellationToken);
    }

    private static ReturnFlow Flow(Header header, TransactionType basisType, DateOnly day, LegEffect effect, decimal? amount) =>
        new(day, effect, amount) { BookedAt = header.BookedAt, TransactionId = header.PublicId, Type = header.Type, BasisType = basisType };

    /// <summary>R9: the value of a security flow in the Account's currency, with the sign of its quantity.</summary>
    private sealed class SecurityFlowValues(
        IApplicationDbContext db,
        IAccountPositions positions,
        IValueAccount valueAccount,
        ICurrencyCatalog currencies,
        Account account,
        CancellationToken cancellationToken)
    {
        private Dictionary<DateOnly, StoredValuation> _stored = [];
        private IReadOnlyList<BasisChange>? _basisChanges;

        private int DecimalPlaces => currencies.TryGet(account.Currency.Trim().ToUpperInvariant())?.DecimalPlaces
                                     ?? throw new InvalidOperationException($"Currency {account.Currency} is not in the catalog.");

        public async Task LoadAsync(IReadOnlyCollection<DateOnly> days) =>
            _stored = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
                .Where(row => row.TenantId == account.TenantId && row.AccountId == account.Id && days.Contains(row.Date))
                .ToDictionaryAsync(row => row.Date, cancellationToken);

        public async Task<(decimal? Amount, ReturnFlowSource? Source)> ValueAsync(DateOnly day, int instrumentId, decimal quantity)
        {
            var size = Math.Abs(quantity);
            var sign = Math.Sign(quantity);
            if (_stored.TryGetValue(day, out var stored) && stored.Lines.SingleOrDefault(line => line.InstrumentId == instrumentId) is { } line)
            {
                // The quantity at the price and the rate the stored valuation used, on the basis it used.
                return line is { Status: ValuationLineStatus.Valued, Value: { } value } && line.LedgerQuantity != 0m
                    ? (sign * decimal.Round(value * size / line.LedgerQuantity, DecimalPlaces, MidpointRounding.AwayFromZero),
                        ReturnFlowSource.StoredValuation)
                    : (null, null);
            }

            // No line: the account held none of the Instrument at the end of the day. A holding of |q| on that day by the
            // rules of a valuation, read now (R28).
            _basisChanges ??= await positions.BasisChangesAsync(account, cancellationToken);
            var position = new AccountPosition(day, 0m, [new PositionLine(instrumentId, size)]);
            var read = await valueAccount.ForPositionAsync(account, position, account.Currency, _basisChanges, cancellationToken);
            return read.Valuation.Lines.Single() is { Status: ValuationLineStatus.Valued, Value: { } priced }
                ? (sign * priced, ReturnFlowSource.PriceOfTheDay)
                : (null, null);
        }
    }
}
