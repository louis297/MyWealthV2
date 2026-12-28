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
/// valuation. A set of accounts is read at once (funds-under-management-report R20): the cash legs, the security legs,
/// the stored lines and the Instruments are each one query, whatever the number of accounts; only a security flow with
/// no stored line is valued one at a time. It names the Accounts and their Tenant itself and does not depend on the
/// tenant query filter, so that a <c>worker</c> job can call it.
/// </summary>
public class AccountFlows(
    IApplicationDbContext db,
    IAccountPositions positions,
    IValueAccount valueAccount,
    ICurrencyCatalog currencies) : IAccountFlows
{
    /// <summary>Up to this many accounts are named in a query; a larger set reads the legs of the Tenant in the period and
    /// keeps those of its accounts, so that no query carries thousands of parameters.</summary>
    private const int MaxAccountsInQuery = 500;

    public async Task<IReadOnlyList<ReturnFlow>> ReadAsync(
        Account account, DateOnly from, DateOnly to, bool fromFirstDay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        var flows = await ReadForAccountsAsync([new AccountFlowSlice(account, from, to, fromFirstDay)], cancellationToken);
        return flows.Select(flow => flow with { AccountId = null, Currency = null, AccountAmount = null }).ToList();
    }

    public async Task<IReadOnlyList<ReturnFlow>> ReadForAccountsAsync(IReadOnlyList<AccountFlowSlice> slices, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(slices);
        if (slices.Count == 0)
        {
            return [];
        }

        var tenantId = slices[0].Account.TenantId;
        if (slices.Any(slice => slice.Account.TenantId != tenantId))
        {
            throw new ArgumentException("The accounts of a set read belong to one Tenant.", nameof(slices));
        }

        var byAccount = slices.ToDictionary(slice => slice.Account.Id);
        var named = byAccount.Count <= MaxAccountsInQuery;
        var ids = named ? byAccount.Keys.ToList() : [];
        var firstDayIds = slices.Where(slice => slice.FromFirstDay).Select(slice => slice.Account.Id).ToList();
        var anyFromFirstDay = firstDayIds.Count > 0;
        var unbounded = anyFromFirstDay && !named;
        var start = LedgerDay.End(slices.Min(slice => slice.From).AddDays(-1));
        var end = LedgerDay.End(slices.Max(slice => slice.To));

        // R6: the legs booked in the widest period of the set, or before it on an account read from its first day.
        var transactions = db.Transactions.IgnoreQueryFilters().Where(transaction => transaction.TenantId == tenantId && transaction.BookedAt < end);
        var headers =
            from transaction in transactions
            join original in db.Transactions.IgnoreQueryFilters() on transaction.OriginalTransactionId equals (int?)original.Id into originals
            from original in originals.DefaultIfEmpty()
            select new
            {
                transaction.Id,
                transaction.PublicId,
                transaction.Type,
                transaction.BookedAt,
                Reason = transaction.AdjustmentDetail == null ? null : (AdjustmentReason?)transaction.AdjustmentDetail.Reason,
                OriginalType = original == null ? null : (TransactionType?)original.Type,
                OriginalReason = original == null || original.AdjustmentDetail == null ? null : (AdjustmentReason?)original.AdjustmentDetail.Reason,
                transaction.SourceKind
            };

        var cashLegs = await (
                from leg in db.TransactionCashLegs.IgnoreQueryFilters()
                join header in headers on leg.TransactionId equals header.Id
                join tax in db.TransactionTaxDetails.IgnoreQueryFilters() on leg.Id equals tax.CashLegId into taxes
                from tax in taxes.DefaultIfEmpty()
                join fee in db.TransactionFeeDetails.IgnoreQueryFilters() on leg.Id equals fee.CashLegId into fees
                from fee in fees.DefaultIfEmpty()
                where leg.TenantId == tenantId
                      && (!named || ids.Contains(leg.AccountId))
                      && (unbounded || header.BookedAt >= start || (anyFromFirstDay && firstDayIds.Contains(leg.AccountId)))
                select new
                {
                    leg.Id,
                    leg.AccountId,
                    leg.TransactionId,
                    leg.Role,
                    leg.Amount,
                    TaxKind = (TaxKind?)tax.Kind,
                    FeeKind = (FeeKind?)fee.Kind,
                    Header = new Header(header.PublicId, header.Type, header.BookedAt, header.Reason, header.OriginalType, header.OriginalReason)
                })
            .ToListAsync(cancellationToken);
        var securityLegs = await (
                from leg in db.TransactionSecurityLegs.IgnoreQueryFilters()
                join header in headers on leg.TransactionId equals header.Id
                where leg.TenantId == tenantId
                      && (!named || ids.Contains(leg.AccountId))
                      && (unbounded || header.BookedAt >= start || (anyFromFirstDay && firstDayIds.Contains(leg.AccountId)))
                select new
                {
                    leg.Id,
                    leg.AccountId,
                    leg.TransactionId,
                    leg.InstrumentId,
                    leg.Quantity,
                    header.SourceKind,
                    Header = new Header(header.PublicId, header.Type, header.BookedAt, header.Reason, header.OriginalType, header.OriginalReason)
                })
            .ToListAsync(cancellationToken);

        // R6: the UTC date of bookedAt, on the days of the leg's own slice; a leg booked before the first day counts on it.
        DateOnly? DayOf(int accountId, DateTimeOffset bookedAt)
        {
            if (!byAccount.TryGetValue(accountId, out var slice) || bookedAt >= LedgerDay.End(slice.To))
            {
                return null;
            }

            if (!slice.FromFirstDay && bookedAt < LedgerDay.End(slice.From.AddDays(-1)))
            {
                return null;
            }

            var day = LedgerDay.Of(bookedAt);
            return day < slice.From ? slice.From : day;
        }

        var rows = new List<(DateTimeOffset BookedAt, int TransactionId, int Order, long LegId, ReturnFlow Flow)>();
        foreach (var leg in cashLegs)
        {
            if (DayOf(leg.AccountId, leg.Header.BookedAt) is not { } day)
            {
                continue;
            }

            var (type, reason) = leg.Header.Basis;
            var effect = LegEffects.OfCash(type, leg.Role, leg.TaxKind, leg.FeeKind, reason);
            if (effect != LegEffect.None)
            {
                rows.Add((leg.Header.BookedAt, leg.TransactionId, 0, leg.Id, Flow(byAccount[leg.AccountId].Account, leg.Header, day, effect, leg.Amount)));
            }
        }

        var securityFlows = securityLegs
            .Select(leg => (Leg: leg, Day: DayOf(leg.AccountId, leg.Header.BookedAt),
                Effect: LegEffects.OfSecurity(leg.Header.Basis.Type, leg.Header.Basis.Reason, leg.Quantity, leg.SourceKind)))
            .Where(row => row.Day is not null && row.Effect != LegEffect.None)
            .ToList();
        if (securityFlows.Count > 0)
        {
            var values = new SecurityFlowValues(db, positions, valueAccount, currencies, tenantId, cancellationToken);
            await values.LoadAsync(securityFlows.Select(row => (row.Leg.AccountId, row.Day!.Value)).Distinct().ToList());
            var instrumentIds = securityFlows.Select(row => row.Leg.InstrumentId).Distinct().ToList();
            var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
                .Where(instrument => instrument.TenantId == tenantId && instrumentIds.Contains(instrument.Id))
                .ToDictionaryAsync(instrument => instrument.Id, instrument => instrument.PublicId, cancellationToken);
            foreach (var (leg, day, effect) in securityFlows)
            {
                var account = byAccount[leg.AccountId].Account;
                var (amount, source) = await values.ValueAsync(account, day!.Value, leg.InstrumentId, leg.Quantity);
                var flow = Flow(account, leg.Header, day.Value, effect, amount) with
                {
                    InstrumentId = instruments[leg.InstrumentId],
                    Quantity = leg.Quantity,
                    ValuedFrom = source
                };
                rows.Add((leg.Header.BookedAt, leg.TransactionId, 1, leg.Id, flow));
            }
        }

        return rows
            .OrderBy(row => row.BookedAt)
            .ThenBy(row => row.TransactionId)
            .ThenBy(row => row.Order)
            .ThenBy(row => row.LegId)
            .Select(row => row.Flow)
            .ToList();
    }

    /// <summary>A Transaction as a leg reads it: its own type, and for a Reversal its original's type and reason.</summary>
    private sealed record Header(
        Guid PublicId,
        TransactionType Type,
        DateTimeOffset BookedAt,
        AdjustmentReason? Reason,
        TransactionType? OriginalType,
        AdjustmentReason? OriginalReason)
    {
        /// <summary>R8: a Reversal is read by the type, and the adjustment reason, of its original.</summary>
        public (TransactionType Type, AdjustmentReason? Reason) Basis =>
            Type == TransactionType.Reversal && OriginalType is { } original
                ? (original, OriginalReason ?? Reason)
                : (Type, Reason);
    }

    private static ReturnFlow Flow(Account account, Header header, DateOnly day, LegEffect effect, decimal? amount) =>
        new(day, effect, amount)
        {
            BookedAt = header.BookedAt,
            TransactionId = header.PublicId,
            Type = header.Type,
            BasisType = header.Basis.Type,
            AccountId = account.PublicId,
            Currency = account.Currency.Trim().ToUpperInvariant(),
            AccountAmount = amount
        };

    /// <summary>R9: the value of a security flow in the Account's currency, with the sign of its quantity.</summary>
    private sealed class SecurityFlowValues(
        IApplicationDbContext db,
        IAccountPositions positions,
        IValueAccount valueAccount,
        ICurrencyCatalog currencies,
        int tenantId,
        CancellationToken cancellationToken)
    {
        private Dictionary<(int AccountId, DateOnly Date), StoredValuation> _stored = [];
        private readonly Dictionary<int, IReadOnlyList<BasisChange>> _basisChanges = [];

        private int DecimalPlaces(Account account) => currencies.TryGet(account.Currency.Trim().ToUpperInvariant())?.DecimalPlaces
                                                      ?? throw new InvalidOperationException($"Currency {account.Currency} is not in the catalog.");

        /// <summary>The stored valuations of the days of the flows, in one query for the accounts and days that have one.</summary>
        public async Task LoadAsync(IReadOnlyCollection<(int AccountId, DateOnly Date)> keys)
        {
            var accountIds = keys.Select(key => key.AccountId).Distinct().ToList();
            var days = keys.Select(key => key.Date).Distinct().ToList();
            var named = accountIds.Count <= MaxAccountsInQuery && days.Count <= MaxAccountsInQuery;
            var (first, last) = (days.Min(), days.Max());
            var rows = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
                .Where(row => row.TenantId == tenantId
                              && (named ? accountIds.Contains(row.AccountId) && days.Contains(row.Date) : row.Date >= first && row.Date <= last))
                .ToListAsync(cancellationToken);
            var wanted = keys.ToHashSet();
            _stored = rows.Where(row => wanted.Contains((row.AccountId, row.Date))).ToDictionary(row => (row.AccountId, row.Date));
        }

        public async Task<(decimal? Amount, ReturnFlowSource? Source)> ValueAsync(Account account, DateOnly day, int instrumentId, decimal quantity)
        {
            var size = Math.Abs(quantity);
            var sign = Math.Sign(quantity);
            if (_stored.TryGetValue((account.Id, day), out var stored) && stored.Lines.SingleOrDefault(line => line.InstrumentId == instrumentId) is { } line)
            {
                // The quantity at the price and the rate the stored valuation used, on the basis it used.
                return line is { Status: ValuationLineStatus.Valued, Value: { } value } && line.LedgerQuantity != 0m
                    ? (sign * decimal.Round(value * size / line.LedgerQuantity, DecimalPlaces(account), MidpointRounding.AwayFromZero),
                        ReturnFlowSource.StoredValuation)
                    : (null, null);
            }

            // No line: the account held none of the Instrument at the end of the day. A holding of |q| on that day by the
            // rules of a valuation, read now (R28).
            if (!_basisChanges.TryGetValue(account.Id, out var basisChanges))
            {
                basisChanges = await positions.BasisChangesAsync(account, cancellationToken);
                _basisChanges[account.Id] = basisChanges;
            }

            var position = new AccountPosition(day, 0m, [new PositionLine(instrumentId, size)]);
            var read = await valueAccount.ForPositionAsync(account, position, account.Currency, basisChanges, cancellationToken);
            return read.Valuation.Lines.Single() is { Status: ValuationLineStatus.Valued, Value: { } priced }
                ? (sign * priced, ReturnFlowSource.PriceOfTheDay)
                : (null, null);
        }
    }
}
