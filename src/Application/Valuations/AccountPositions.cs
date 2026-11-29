using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Valuations;

/// <summary>The position of a day and the basis changes of its lines (account-valuation R3–R5, R18).</summary>
public interface IAccountPositions
{
    Task<AccountPositionRead> ReadAsync(Account account, DateOnly day, CancellationToken cancellationToken);

    /// <summary>R18: the entitlement postings on the Account of any <c>bookedAt</c>.</summary>
    Task<IReadOnlyList<BasisChange>> BasisChangesAsync(Account account, CancellationToken cancellationToken);
}

/// <summary>The position of a day with the entitlement postings that R18 compares with its prices.</summary>
public sealed record AccountPositionRead(AccountPosition Position, IReadOnlyList<BasisChange> BasisChanges);

/// <summary>
/// Account valuation R3–R5: the cash legs and the security legs on the Account booked before the day ended, each
/// Transaction from its own <c>bookedAt</c>, a Reversal too. The ledger quantity and the cost of the day of each line come
/// from one read of the security legs (cost-on-a-past-day R19). Reads ignore the tenant filter and name the Account's
/// tenant themselves, so that a <c>worker</c> run can call this with no current tenant.
/// </summary>
public class AccountPositions(IApplicationDbContext db) : IAccountPositions
{
    public async Task<AccountPositionRead> ReadAsync(Account account, DateOnly day, CancellationToken cancellationToken)
    {
        var end = LedgerDay.End(day);

        // R3: every role, reserved and unsettled cash in full; not rounded.
        var cash = await (
                from leg in db.TransactionCashLegs.IgnoreQueryFilters()
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                where leg.TenantId == account.TenantId && leg.AccountId == account.Id && transaction.BookedAt < end
                select (decimal?)leg.Amount)
            .SumAsync(cancellationToken) ?? 0m;

        // R4, cost-on-a-past-day R19: one read of the security legs booked before the day ended, with what the holding
        // walk needs and the bookedAt of the other Transaction of a reversed pair.
        var legs = await (
                from leg in db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking()
                join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on leg.TransactionId equals transaction.Id
                join instrument in db.Instruments.IgnoreQueryFilters().AsNoTracking() on leg.InstrumentId equals instrument.Id
                join pair in db.Transactions.IgnoreQueryFilters().AsNoTracking()
                    on transaction.ReversedByTransactionId ?? transaction.OriginalTransactionId equals (int?)pair.Id into pairs
                from pair in pairs.DefaultIfEmpty()
                where leg.TenantId == account.TenantId && leg.AccountId == account.Id && transaction.BookedAt < end
                select new
                {
                    leg.InstrumentId,
                    instrument.QuoteCurrency,
                    transaction.Id,
                    transaction.PublicId,
                    transaction.BookedAt,
                    transaction.Type,
                    Reversed = transaction.ReversedByTransactionId != null,
                    leg.Quantity,
                    leg.CostAmount,
                    PairBookedAt = pair == null ? (DateTimeOffset?)null : pair.BookedAt
                })
            .ToListAsync(cancellationToken);

        // R4: the ledger quantity of each Instrument is the sum of its legs; a sum of 0 is left out. Cost-on-a-past-day
        // R3, R9, R10: the cost is the holding walk cut at the end of the day.
        var lines = legs
            .GroupBy(row => row.InstrumentId)
            .Select(group => (InstrumentId: group.Key, Quantity: group.Sum(row => row.Quantity), Rows: group.ToList()))
            .Where(group => group.Quantity != 0m)
            .OrderBy(group => group.InstrumentId)
            .Select(group =>
            {
                var walk = HoldingWalk.WalkAt(
                    group.Rows.Select(row => new HoldingLeg(
                        row.Id, row.PublicId, row.BookedAt, row.Type, row.Reversed, row.Quantity, row.CostAmount, row.PairBookedAt)),
                    end);
                return new PositionLine(
                    group.InstrumentId, group.Quantity, new PositionCost(walk.Cost, group.Rows[0].QuoteCurrency.Trim()));
            })
            .ToList();

        return new AccountPositionRead(new AccountPosition(day, cash, lines), await BasisChangesAsync(account, cancellationToken));
    }

    /// <summary>
    /// R18: the entitlement postings on the Account of any <c>bookedAt</c>: a <c>Split</c> or <c>Bonus</c> with source
    /// <c>CorporateAction</c>, not reversed, whose corporate action has origin <c>Manual</c>, with the ex-date and ratio
    /// of its detail. A corporate action from the feed and a hand <c>Split</c> on an External account are not read
    /// (R19).
    /// </summary>
    public async Task<IReadOnlyList<BasisChange>> BasisChangesAsync(Account account, CancellationToken cancellationToken)
    {
        var rows = await (
                from transaction in db.Transactions.IgnoreQueryFilters()
                join detail in db.TransactionCorporateActionDetails.IgnoreQueryFilters() on transaction.Id equals detail.TransactionId
                join leg in db.TransactionSecurityLegs.IgnoreQueryFilters() on transaction.Id equals leg.TransactionId
                join action in db.CorporateActions.IgnoreQueryFilters() on transaction.SourcePublicId equals (Guid?)action.PublicId
                where transaction.TenantId == account.TenantId
                      && leg.AccountId == account.Id
                      && (transaction.Type == TransactionType.Split || transaction.Type == TransactionType.Bonus)
                      && transaction.SourceKind == TransactionSourceKind.CorporateAction
                      && transaction.ReversedByTransactionId == null
                      && action.TenantId == account.TenantId
                      && action.Origin == CorporateActionOrigin.Manual
                select new
                {
                    leg.InstrumentId,
                    detail.ExDate,
                    transaction.BookedAt,
                    detail.Kind,
                    detail.RatioNew,
                    detail.RatioHeld
                })
            .ToListAsync(cancellationToken);
        return rows
            .Select(row => new BasisChange(row.InstrumentId, row.ExDate, row.BookedAt, row.Kind, row.RatioNew, row.RatioHeld))
            .ToList();
    }
}
