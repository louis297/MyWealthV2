using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Reports.CustomerUnitConfirmation;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Scope and items of dealing instructions (docs/features/fund-dealing.md R1, R41, R42).</summary>
internal static class DealingInstructionReader
{
    /// <summary>R1: the instructions of the Accounts the caller may read.</summary>
    public static IQueryable<DealingInstruction> Scope(IApplicationDbContext db, ICurrentUser currentUser) =>
        OnAccounts(db, AccountScope.Readable(db, currentUser));

    /// <summary>R1: the instructions a write of the caller may name.</summary>
    public static IQueryable<DealingInstruction> WritableScope(IApplicationDbContext db, ICurrentUser currentUser) =>
        OnAccounts(db, AccountScope.Writable(db, currentUser));

    public static async Task<List<DealingInstructionDto>> ItemsAsync(
        IApplicationDbContext db, IReadOnlyList<DealingInstruction> rows, CancellationToken cancellationToken)
    {
        var names = await NamesAsync(db, rows, cancellationToken);
        return rows.Select(row =>
        {
            var (fund, symbol, owned, settlement, documents) = names(row);
            return new DealingInstructionDto(row, fund, symbol, owned, settlement, documents);
        }).ToList();
    }

    public static async Task<DealingInstructionDetailDto> DetailAsync(
        IApplicationDbContext db, ICurrentUser currentUser, DealingInstruction row, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (fund, symbol, owned, settlement, documents) = (await NamesAsync(db, [row], cancellationToken))(row);
        var personIds = new[] { row.EnteredByUserId, row.CancelledByUserId }.OfType<int>().ToList();
        var people = await db.Users.AsNoTracking()
            .Where(user => personIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);
        Guid? transactionId = row.TransactionId is not { } transaction
            ? null
            : await db.Transactions.AsNoTracking().Where(item => item.Id == transaction).Select(item => item.PublicId).SingleAsync(cancellationToken);

        // R42: a Customer reads neither who did it, the internal note nor the payment between the two pools.
        var customerView = currentUser.Role == UserRole.Customer;
        return new DealingInstructionDetailDto(row, fund, symbol, owned, settlement, documents)
        {
            CanCancel = row.CanCancel(now),
            EnteredBy = customerView ? null : people[row.EnteredByUserId],
            Memo = customerView ? null : row.Memo,
            TransactionId = transactionId,
            DealingSettlementId = customerView ? null : settlement?.PublicId,
            CancelledBy = customerView || row.CancelledByUserId is not { } cancelledBy ? null : people[cancelledBy]
        };
    }

    private static IQueryable<DealingInstruction> OnAccounts(IApplicationDbContext db, IQueryable<Account> accounts) =>
        db.DealingInstructions.Where(row => accounts.Any(account => account.Id == row.AccountId));

    /// <summary>What an item says beside its own row, by instruction: the fund, its symbol, the Account with its Customer, the
    /// settlement of its money and its documents. Each is one read for all <paramref name="rows"/>.</summary>
    private static async Task<Func<DealingInstruction, (ManagedFund Fund, string Symbol, OwnedAccount Owned, DealingSettlement? Settlement, UnitDocumentsDto Documents)>> NamesAsync(
        IApplicationDbContext db, IReadOnlyList<DealingInstruction> rows, CancellationToken cancellationToken)
    {
        var fundIds = rows.Select(row => row.ManagedFundId).Distinct().ToList();
        var accountIds = rows.Select(row => row.AccountId).Distinct().ToList();
        var funds = await db.ManagedFunds.AsNoTracking()
            .Where(fund => fundIds.Contains(fund.Id))
            .ToDictionaryAsync(fund => fund.Id, cancellationToken);
        var symbols = await db.Instruments.AsNoTracking()
            .Where(unit => unit.ManagedFundId != null && fundIds.Contains(unit.ManagedFundId.Value))
            .ToDictionaryAsync(unit => unit.ManagedFundId!.Value, unit => unit.Symbol, cancellationToken);
        var accounts = await OwnedAccount.Query(db).AsNoTracking()
            .Where(owned => accountIds.Contains(owned.Account.Id))
            .ToDictionaryAsync(owned => owned.Account.Id, cancellationToken);
        var settlementIds = rows.Select(row => row.DealingSettlementId).OfType<int>().Distinct().ToList();
        var settlements = await db.DealingSettlements.AsNoTracking()
            .Where(settlement => settlementIds.Contains(settlement.Id))
            .ToDictionaryAsync(settlement => settlement.Id, cancellationToken);
        var documents = await UnitDocuments.ForInstructionsAsync(db, rows.Select(row => row.PublicId).ToList(), cancellationToken);
        return row => (
            funds[row.ManagedFundId], symbols[row.ManagedFundId], accounts[row.AccountId],
            row.DealingSettlementId is { } settlementId ? settlements[settlementId] : null, documents[row.PublicId]);
    }
}
