using MyWealthV2.Application.AccountClosures;
using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.ValueObjects;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions.Commands.ReverseTransaction;

[Authorize(Policy = Policies.TransactionsCreate)]
public class ReverseTransactionCommand : IRequest<IdempotentResult>
{
    public Guid Id { get; set; }

    public string? IdempotencyKey { get; set; }

    public string? RequestMethod { get; set; }

    public string? RequestPath { get; set; }
}

public class ReverseTransactionCommandValidator : AbstractValidator<ReverseTransactionCommand>
{
    public ReverseTransactionCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.IdempotencyKey)
            .Must(key => Guid.TryParse(key, out _))
            .WithMessage("Idempotency-Key is required and must be a UUID.");
    }
}

public class ReverseTransactionCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider time,
    ICurrencyCatalog currencies,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<ReverseTransactionCommand, IdempotentResult>
{
    public async Task<IdempotentResult> Handle(ReverseTransactionCommand request, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(request.Id, cancellationToken);

        var key = Guid.Parse(request.IdempotencyKey!);
        var hash = TransactionRequestHash.Compute(
            request.RequestMethod ?? "POST",
            request.RequestPath ?? $"/transactions/{request.Id}/reverse",
            new { });

        IdempotentResult? result = null;
        try
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                result = await ReverseAsync(request, loaded, key, hash, token);
            }, cancellationToken);
        }
        catch (ValidationException exception) when (IsUniqueConstraint(exception))
        {
            var replay = await FindRecordAsync(loaded.Transaction.TenantId, key, cancellationToken);
            if (replay is not null)
            {
                return ReplayOrConflict(replay, hash);
            }

            throw;
        }

        return result!;
    }

    private async Task<IdempotentResult> ReverseAsync(
        ReverseTransactionCommand request,
        LoadedTransaction loaded,
        Guid key,
        string hash,
        CancellationToken cancellationToken)
    {
        var existing = await FindRecordAsync(loaded.Transaction.TenantId, key, cancellationToken);
        if (existing is not null)
        {
            return ReplayOrConflict(existing, hash);
        }

        if (loaded.LegAccounts.Any(leg => leg.Account.Status == AccountStatus.Closed))
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, "Cannot reverse a transaction while the account is closed. Reopen the account first.")
            ]);
        }

        var disabled = loaded.LegAccounts.FirstOrDefault(leg => leg.Customer is { Status: UserStatus.Disabled });
        if (disabled?.Customer is { } customer)
        {
            throw new TargetDisabledException(
                "user",
                customer.PublicId,
                "User is disabled",
                "Cannot reverse a transaction while the customer is disabled. Enable the customer first.");
        }

        foreach (var leg in loaded.LegAccounts)
        {
            await db.LockAccountAsync(leg.Account.Id, cancellationToken);
        }

        // Account closure R12: no reverse with a leg on a closing account, checked under the locks.
        await AccountClosing.EnsureNotClosingAsync(
            db, loaded.LegAccounts.Select(leg => leg.Account.Id).ToList(), cancellationToken);

        // Adjustment review R15: an Adjustment is never reversed, whatever its source and whoever asks. Runs where
        // transaction-source R13 runs and before it, so every adjustment gets this message.
        if (loaded.Transaction.Type == TransactionType.Adjustment)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, Domain.Entities.Transaction.AdjustmentReverseMessage)
            ]);
        }

        // Fund-pricing-errors R30: units and money alike, and before the refusal of a deal, since the units are a UnitIssue.
        if (loaded.Transaction.SourceKind == TransactionSourceKind.PricingErrorCompensation)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, Domain.Entities.Transaction.CompensationReverseMessage)
            ]);
        }

        // Fund-tax R23: the same for the units that tax moved.
        if (loaded.Transaction.SourceKind == TransactionSourceKind.FundTax)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, Domain.Entities.Transaction.FundTaxReverseMessage)
            ]);
        }

        // Fund-dealing R21: units are issued and cancelled by the fund, and the register has a line for each.
        if (loaded.Transaction.IsUnitDeal)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, Domain.Entities.Transaction.UnitReverseMessage)
            ]);
        }

        // Transaction source R13, R14: every leg account has the same custody mode (custody-modes R9), so the
        // first one decides. Runs before the portfolio trade lock and the already-reversed check.
        if (!CustodyRules.AllowsHandReverse(loaded.LegAccounts[0].Account.CustodyMode, loaded.Transaction.Source.Kind))
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, CustodyRules.HandReverseMessage)
            ]);
        }

        // Period-close R15, R20 (roadmap Q10): an original booked in the closed period is not reversed by hand, on
        // either custody mode. Read after the leg locks, before the reverse check.
        ClosedPeriodGuard.EnsureNotClosed(
            await ClosedPeriodGuard.ReadAsync(db, loaded.Transaction.TenantId, cancellationToken), loaded.Transaction.BookedAt);

        var header = await db.Transactions.AsNoTracking()
            .Where(row => row.Id == loaded.Transaction.Id)
            .Select(row => new { row.Type, row.ReversedByTransactionId })
            .SingleAsync(cancellationToken);
        foreach (var leg in loaded.LegAccounts)
        {
            await PortfolioTradeLock.RejectIfAssignedAsync(db, leg.Account.Id, header.Type, cancellationToken);
        }

        if (header.Type == TransactionType.Reversal || header.ReversedByTransactionId is not null)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, "This transaction has already been reversed.")
            ]);
        }
        var currentSums = new Dictionary<int, decimal>();
        foreach (var leg in loaded.LegAccounts)
        {
            currentSums[leg.Account.Id] = await TransactionCash.SumAsync(db, leg.Account.Id, cancellationToken);
        }

        var currentQuantities = await CurrentQuantitiesAsync(loaded, cancellationToken);
        Domain.Entities.Transaction reversal;
        try
        {
            reversal = loaded.Transaction.Reverse(
                TransactionSource.Manual, time.GetUtcNow(), currentSums, currentQuantities);
        }
        catch (DomainException exception)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, exception.Message)
            ]);
        }

        // Reverse-in-any-order R8–R12: the reverse check of each holding, after the checks of now and before anything
        // is written.
        var holdings = loaded.Transaction.SecurityLegs.Select(leg => (leg.AccountId, leg.InstrumentId)).Distinct().ToList();
        await ReverseHoldingCheck.EnsureAsync(
            db, loaded.Transaction.TenantId, loaded.Transaction.Id, holdings, cancellationToken);

        // Reverse-in-any-order R13–R17: on an External account the cash of each leg account the reverse takes cash
        // from is checked along the walk; a Custodial account keeps the balance of now. Custody modes R9: every leg
        // account has the same custody mode, so the first one decides.
        if (loaded.LegAccounts[0].Account.CustodyMode == CustodyMode.External)
        {
            await ReverseCashCheck.EnsureAsync(db, loaded.Transaction.TenantId, loaded.Transaction, cancellationToken);
        }

        db.Transactions.Add(reversal);
        var body = JsonSerializer.Serialize(new { id = reversal.PublicId });
        db.IdempotencyRecords.Add(IdempotencyRecord.Create(
            loaded.Transaction.TenantId,
            key,
            request.RequestMethod ?? "POST",
            request.RequestPath ?? $"/transactions/{request.Id}/reverse",
            hash,
            201,
            body,
            time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);

        // Reverse-in-any-order R18–R20: a ledger replay of each holding with the pair left out, on both custody modes,
        // in place of the projection upsert. Its record names the Reversal and the caller.
        try
        {
            foreach (var (accountId, instrumentId) in holdings)
            {
                var replay = await ledgerReplays.ReplayHoldingAsync(
                    loaded.Transaction.TenantId,
                    accountId,
                    instrumentId,
                    LedgerReplayCause.Reversal,
                    currentUser.Person?.Id,
                    cancellationToken,
                    reversal.Id);
                ReverseHoldingCheck.EnsureRebuilt(replay.Plan);
            }
        }
        catch (DomainException exception)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, exception.Message)
            ]);
        }

        foreach (var leg in loaded.LegAccounts)
        {
            var postedSum = await TransactionCash.SumAsync(db, leg.Account.Id, cancellationToken);
            if (postedSum < 0)
            {
                throw new ValidationException([
                    new ValidationFailure(string.Empty, "Cash balance cannot become negative.")
                ]);
            }

            var change = reversal.CashLegs.Where(item => item.AccountId == leg.Account.Id).Sum(item => item.Amount);
            await AvailableCashGuard.EnsureAsync(db, currencies, leg.Account, postedSum, change, cancellationToken);
        }

        return new IdempotentResult(201, body);
    }

    private async Task<LoadedTransaction> LoadAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var query = db.Transactions.Where(row => row.PublicId == publicId);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            query = query.Where(row => row.TenantId == currentUser.TenantId);
        }

        // The FX, adjustment, fee, tax and dividend details are copied to the Reversal (FX conversions R17,
        // adjustments R18, trade-fees R19, external-income R19).
        var transaction = await query
                              .Include(row => row.FxDetail)
                              .Include(row => row.AdjustmentDetail)
                              .Include(row => row.FeeDetails)
                              .Include(row => row.TaxDetails)
                              .Include(row => row.DividendDetail)
                              .SingleOrDefaultAsync(cancellationToken)
                          ?? throw new NotFoundException("Transaction", publicId);

        var legAccounts = await (
            from legAccount in TransactionLegAccounts.Query(db)
            join owned in OwnedAccount.Query(db) on legAccount.AccountId equals owned.Account.Id
            where legAccount.TransactionId == transaction.Id
            orderby owned.Account.Id
            select owned).ToListAsync(cancellationToken);

        // Write authority covers every leg account (leg-accounts R6, managed-funds R13).
        var legAccountIds = legAccounts.Select(leg => leg.Account.Id).Distinct().ToList();
        var writable = await AccountScope.Writable(db, currentUser)
            .CountAsync(account => legAccountIds.Contains(account.Id), cancellationToken);
        if (legAccounts.Count == 0
            || legAccounts.Any(leg => leg.Account.TenantId != transaction.TenantId)
            || writable != legAccountIds.Count)
        {
            throw new NotFoundException("Transaction", publicId);
        }

        await db.LoadCashLegsAsync(transaction, cancellationToken);
        await db.LoadSecurityLegsAsync(transaction, cancellationToken);
        return new LoadedTransaction(transaction, legAccounts);
    }

    private async Task<IReadOnlyDictionary<(int AccountId, int InstrumentId), decimal>?> CurrentQuantitiesAsync(
        LoadedTransaction loaded,
        CancellationToken cancellationToken)
    {
        if (loaded.Transaction.SecurityLegs.Count == 0)
        {
            return null;
        }

        var quantities = new Dictionary<(int AccountId, int InstrumentId), decimal>();
        foreach (var leg in loaded.Transaction.SecurityLegs)
        {
            var holding = await db.Holdings.AsNoTracking().SingleOrDefaultAsync(
                row => row.AccountId == leg.AccountId && row.InstrumentId == leg.InstrumentId,
                cancellationToken);
            quantities[(leg.AccountId, leg.InstrumentId)] = holding?.Quantity ?? 0m;
        }

        return quantities;
    }

    private Task<IdempotencyRecord?> FindRecordAsync(int tenantId, Guid key, CancellationToken cancellationToken) =>
        db.IdempotencyRecords.SingleOrDefaultAsync(
            record => record.TenantId == tenantId && record.Key == key,
            cancellationToken);

    private static IdempotentResult ReplayOrConflict(IdempotencyRecord existing, string hash)
    {
        if (!string.Equals(existing.RequestHash, hash, StringComparison.Ordinal))
        {
            throw new IdempotencyConflictException();
        }

        return new IdempotentResult(existing.ResponseStatus, existing.ResponseBody);
    }

    private static bool IsUniqueConstraint(ValidationException exception) =>
        exception.Errors.Values.Any(messages => messages.Contains("A unique constraint was violated."));

    private sealed record LoadedTransaction(
        Domain.Entities.Transaction Transaction,
        IReadOnlyList<OwnedAccount> LegAccounts);
}
