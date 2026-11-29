using System.Globalization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Backdated entries R6–R9, R35: the cash check of a hand entry on an External account. Runs after the entry is saved,
/// inside the command's database transaction and under the Account lock, so a refusal writes nothing.
/// </summary>
internal static class EntryCashCheck
{
    /// <summary>Posting R9: the message of a step below 0 that is the entry's own and the last one.</summary>
    public const string NegativeMessage = "Cash balance cannot become negative.";

    /// <summary>
    /// Walks the cash of <paramref name="accountId"/> with the saved <paramref name="transactionId"/> in its place and a
    /// reversed pair left out (R6). An entry whose step takes cash (R7) is refused when a balance from its own step on is
    /// below 0 (R8); an earlier step is not read (R9).
    /// </summary>
    public static async Task EnsureAsync(
        IApplicationDbContext db,
        int tenantId,
        int accountId,
        int transactionId,
        CancellationToken cancellationToken)
    {
        var walk = CashWalk.Walk(await ReadAsync(db, tenantId, accountId, leaveReversedPairOut: true, cancellationToken));
        var own = walk.Steps.FirstOrDefault(step => step.TransactionId == transactionId);
        if (own is null || own.Amount >= 0m || walk.FirstBelowZeroFrom(transactionId) is not { } below)
        {
            return;
        }

        var message = below.TransactionId == transactionId && ReferenceEquals(below, walk.Steps[^1])
            ? NegativeMessage
            : $"The cash balance would be below zero on {DateOf(below.BookedAt)} (UTC).";
        throw new ValidationException([new ValidationFailure(string.Empty, message)]);
    }

    /// <summary>The cash legs of one Account as the cash walk takes them. Every query names the Tenant; the tenant
    /// filter is not relied on, because a SystemAdmin has no Tenant.</summary>
    public static async Task<List<CashWalkLeg>> ReadAsync(
        IApplicationDbContext db,
        int tenantId,
        int accountId,
        bool leaveReversedPairOut,
        CancellationToken cancellationToken) =>
        await (
                from leg in db.TransactionCashLegs.IgnoreQueryFilters().AsNoTracking()
                join transaction in db.Transactions.IgnoreQueryFilters().AsNoTracking() on leg.TransactionId equals transaction.Id
                where leg.TenantId == tenantId && transaction.TenantId == tenantId && leg.AccountId == accountId
                      && (!leaveReversedPairOut
                          || (transaction.ReversedByTransactionId == null && transaction.Type != TransactionType.Reversal))
                select new CashWalkLeg(transaction.Id, transaction.PublicId, transaction.BookedAt, transaction.Type, leg.Amount))
            .ToListAsync(cancellationToken);

    /// <summary>R35: the UTC date of a step.</summary>
    public static string DateOf(DateTimeOffset bookedAt) =>
        bookedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
