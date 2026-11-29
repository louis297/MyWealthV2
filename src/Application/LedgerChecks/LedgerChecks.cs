using System.Data;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;

namespace MyWealthV2.Application.LedgerChecks;

/// <summary>The check of one holding, by its internal keys (ledger-check R17–R20).</summary>
public sealed record HoldingCheckRow(int AccountId, int InstrumentId, HoldingCheck Check);

/// <summary>The cash walk of one Account, by its internal key (ledger-check R14–R16).</summary>
public sealed record CashCheckRow(int AccountId, CashWalkResult Walk);

/// <summary>Every holding and every Account walked, and the platform time of the read (ledger-check R26).</summary>
public sealed record LedgerCheckRead(
    DateTimeOffset ReadAt,
    IReadOnlyList<HoldingCheckRow> Holdings,
    IReadOnlyList<CashCheckRow> Accounts);

/// <summary>
/// Works the ledger check out from the ledger as it stands (ledger-check §7). Roadmap LR2 calls the same walk before
/// it writes.
/// </summary>
public interface ILedgerChecks
{
    /// <summary>
    /// R17, R26: walks every holding with a security leg and every Account with a cash leg of the Tenant, or of one of
    /// its Accounts, from one read at SNAPSHOT. Writes nothing.
    /// </summary>
    Task<LedgerCheckRead> CheckAsync(int tenantId, int? accountId, CancellationToken cancellationToken);
}

/// <summary>
/// R17, R26: reads the security legs, the <c>Holdings</c> rows and the cash legs in one SNAPSHOT transaction, so that
/// the legs and the rows are seen together, and walks them with <see cref="HoldingCheck.Compute"/> and
/// <see cref="CashWalk.Walk"/>. Every query names the Tenant; the tenant filter is not relied on, because a SystemAdmin
/// has no Tenant. It takes no lock and writes nothing (R2).
/// </summary>
public sealed class LedgerChecks(IApplicationDbContext db, TimeProvider time) : ILedgerChecks
{
    public async Task<LedgerCheckRead> CheckAsync(int tenantId, int? accountId, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var at = time.GetUtcNow();
        List<SecurityRow> security = [];
        List<ProjectionRow> projections = [];
        List<CashRow> cash = [];
        await db.ExecuteInTransactionAsync(IsolationLevel.Snapshot, async token =>
        {
            at = time.GetUtcNow();
            security = await (
                    from leg in db.TransactionSecurityLegs.IgnoreQueryFilters().AsNoTracking()
                    join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on leg.TransactionId equals transaction.Id
                    where leg.TenantId == tenantId && transaction.TenantId == tenantId
                                                   && (accountId == null || leg.AccountId == accountId)
                    select new SecurityRow(
                        leg.AccountId,
                        leg.InstrumentId,
                        transaction.Id,
                        transaction.PublicId,
                        transaction.BookedAt,
                        transaction.Type,
                        transaction.ReversedByTransactionId != null,
                        leg.Quantity,
                        leg.CostAmount))
                .ToListAsync(token);
            projections = await db.Holdings.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId && (accountId == null || row.AccountId == accountId))
                .Select(row => new ProjectionRow(row.AccountId, row.InstrumentId, row.Quantity, row.CostAmount))
                .ToListAsync(token);

            // R14: the cash legs of one Transaction on one Account are one step, so they are summed here.
            // Backdated entries R33: on an External account a reversed Transaction and its Reversal are left out, as the
            // entry check reads it; a Custodial account is read as booked (R15).
            cash = await (
                    from leg in db.TransactionCashLegs.IgnoreQueryFilters().AsNoTracking()
                    join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on leg.TransactionId equals transaction.Id
                    join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on leg.AccountId equals account.Id
                    where leg.TenantId == tenantId && transaction.TenantId == tenantId
                                                   && (accountId == null || leg.AccountId == accountId)
                                                   && (account.CustodyMode != CustodyMode.External
                                                       || (transaction.ReversedByTransactionId == null
                                                           && transaction.Type != TransactionType.Reversal))
                    group leg by new { leg.AccountId, transaction.Id, transaction.PublicId, transaction.BookedAt, transaction.Type }
                    into grouped
                    select new CashRow(
                        grouped.Key.AccountId,
                        grouped.Key.Id,
                        grouped.Key.PublicId,
                        grouped.Key.BookedAt,
                        grouped.Key.Type,
                        grouped.Sum(leg => leg.Amount)))
                .ToListAsync(token);
        }, cancellationToken);

        var rows = projections.ToDictionary(row => (row.AccountId, row.InstrumentId));
        var holdings = security
            .GroupBy(row => (row.AccountId, row.InstrumentId))
            .Select(group =>
            {
                var legs = group
                    .Select(row => new HoldingLeg(
                        row.TransactionId, row.TransactionPublicId, row.BookedAt, row.Type, row.Reversed, row.Quantity, row.Cost))
                    .ToList();
                var projection = rows.TryGetValue(group.Key, out var row)
                    ? new HoldingFigure(row.Quantity, row.Cost)
                    : null;
                return new HoldingCheckRow(group.Key.AccountId, group.Key.InstrumentId, HoldingCheck.Compute(legs, projection));
            })
            .ToList();
        var accounts = cash
            .GroupBy(row => row.AccountId)
            .Select(group => new CashCheckRow(
                group.Key,
                CashWalk.Walk(group.Select(row =>
                    new CashWalkLeg(row.TransactionId, row.TransactionPublicId, row.BookedAt, row.Type, row.Amount)))))
            .ToList();
        return new LedgerCheckRead(at, holdings, accounts);
    }

    private sealed record SecurityRow(
        int AccountId,
        int InstrumentId,
        int TransactionId,
        Guid TransactionPublicId,
        DateTimeOffset BookedAt,
        TransactionType Type,
        bool Reversed,
        decimal Quantity,
        decimal Cost);

    private sealed record ProjectionRow(int AccountId, int InstrumentId, decimal Quantity, decimal Cost);

    private sealed record CashRow(
        int AccountId,
        int TransactionId,
        Guid TransactionPublicId,
        DateTimeOffset BookedAt,
        TransactionType Type,
        decimal Amount);
}
