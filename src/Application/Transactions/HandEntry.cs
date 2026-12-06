using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.AccountClosures;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Ledger;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// What a hand entry on one Account tells <see cref="HandEntry"/> (transaction-create-routes R4). <paramref name="RefusalKey"/>
/// is the <c>errors</c> key of the custody refusal (R5): <c>AccountId</c> on a route of the type.
/// </summary>
internal sealed record HandEntryRequest(
    Guid? TenantId,
    Guid AccountId,
    TransactionType Type,
    DateTimeOffset? BookedAt,
    string? IdempotencyKey,
    string Method,
    string Path,
    string RefusalKey);

/// <summary>The Account a hand entry is written on, as <see cref="HandEntry"/> loaded and locked it.</summary>
internal sealed class HandEntryScope(
    IApplicationDbContext db,
    Tenant tenant,
    Account account,
    User customer,
    TransactionType type,
    DateTimeOffset bookedAt)
{
    public Tenant Tenant { get; } = tenant;

    public Account Account { get; } = account;

    public User Customer { get; } = customer;

    public TransactionType Type { get; } = type;

    /// <summary>The caller's <c>bookedAt</c>, required and not in the closed period (R6).</summary>
    public DateTimeOffset BookedAt { get; } = bookedAt;

    public Task<decimal> CashSumAsync(CancellationToken cancellationToken) =>
        TransactionCash.SumAsync(db, Account.Id, cancellationToken);

    public Task<int> TransactionCountAsync(CancellationToken cancellationToken) =>
        TransactionCash.CountAsync(db, Account.Id, cancellationToken);

    /// <summary>An Instrument of the Account's tenant, else 404; a disabled one → 400 at <paramref name="disabledKey"/>.</summary>
    public async Task<Instrument> ActiveInstrumentAsync(Guid publicId, string disabledKey, CancellationToken cancellationToken)
    {
        var instrument = await db.Instruments.SingleOrDefaultAsync(
                             row => row.PublicId == publicId && row.TenantId == Tenant.Id,
                             cancellationToken)
                         ?? throw new NotFoundException("Instrument", publicId);
        if (!instrument.IsActive)
        {
            throw new ValidationException([new ValidationFailure(disabledKey, "Instrument is disabled.")]);
        }

        return instrument;
    }

    /// <summary>
    /// Backdated entries R12–R14, R16, R17: the holding as it stood at the entry's place, refused when its walk has a
    /// fault before the place or a <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> after it, or, for a <c>Sell</c> or
    /// <c>StockOut</c>, when more was taken than was held there.
    /// </summary>
    public async Task<(decimal Quantity, decimal Cost)> HeldAsync(
        int instrumentId,
        decimal quantity,
        CancellationToken cancellationToken)
    {
        var position = await HoldingPositions.PositionAtAsync(
            db, Tenant.Id, Account.Id, instrumentId, BookedAt, cancellationToken);
        EntryHoldingCheck.EnsureWalkable(position);
        EntryHoldingCheck.EnsureNoLaterStatedQuantity(position);
        if (HoldingWalk.IsReleasing(Type))
        {
            EntryHoldingCheck.EnsureHeld(position, quantity, BookedAt);
        }

        return (position.Quantity, position.Cost!.Value);
    }
}

/// <summary>
/// Transaction-create-routes R4–R8, R10: the steps every hand entry on one External account shares, in the order of
/// R4 from the tenant on. The handler of a family gives the hash body and builds the <see cref="Transaction"/>
/// (step 11); this class does the rest in one database transaction. A Custodial account is refused at step 9 for every
/// type a hand entry takes, so nothing after it reads the custody mode.
/// </summary>
internal sealed class HandEntry(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
{
    public const string CashBelowZeroMessage = "Cash balance cannot become negative.";

    public async Task<IdempotentResult> PostAsync(
        HandEntryRequest request,
        object hashBody,
        Func<HandEntryScope, CancellationToken, Task<Transaction>> build,
        CancellationToken cancellationToken)
    {
        var tenant = await ResolveTenantAsync(request.TenantId, cancellationToken);
        var key = Guid.Parse(request.IdempotencyKey!);
        // R8: the method, the path and every field of the body.
        var hash = TransactionRequestHash.Compute(request.Method, request.Path, hashBody);

        IdempotentResult? result = null;
        try
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                result = await CreateAsync(request, tenant, key, hash, build, token);
            }, cancellationToken);
        }
        catch (ValidationException exception) when (IsUniqueConstraint(exception))
        {
            var existing = await FindRecordAsync(tenant.Id, key, cancellationToken);
            if (existing is not null)
            {
                return ReplayOrConflict(existing, hash);
            }

            throw;
        }

        return result!;
    }

    private async Task<IdempotentResult> CreateAsync(
        HandEntryRequest request,
        Tenant tenant,
        Guid key,
        string hash,
        Func<HandEntryScope, CancellationToken, Task<Transaction>> build,
        CancellationToken cancellationToken)
    {
        var existing = await FindRecordAsync(tenant.Id, key, cancellationToken);
        if (existing is not null)
        {
            return ReplayOrConflict(existing, hash);
        }

        if (!tenant.IsActive)
        {
            throw new TargetDisabledException(
                "tenant",
                tenant.PublicId,
                "Tenant is disabled",
                "Cannot create a transaction while the tenant is disabled. Enable the tenant first.");
        }

        var (account, customer) = await LoadAccountAsync(request.AccountId, tenant.Id, cancellationToken);
        await db.LockAccountAsync(account.Id, cancellationToken);

        if (account.Status == AccountStatus.Closed)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, "Cannot post a transaction while the account is closed. Reopen the account first.")
            ]);
        }

        // Account closure R12: a closing account accepts no hand write.
        await AccountClosing.EnsureNotClosingAsync(db, account.Id, cancellationToken);

        if (customer.Status == UserStatus.Disabled)
        {
            throw new TargetDisabledException(
                "user",
                customer.PublicId,
                "User is disabled",
                "Cannot create a transaction while the customer is disabled. Enable the customer first.");
        }

        // R5, custody modes R5, R6: the manual entry matrix, before every type-specific check.
        if (CustodyRules.RefusalMessage(account.CustodyMode, request.Type) is { } refusal)
        {
            throw new ValidationException([new ValidationFailure(request.RefusalKey, refusal)]);
        }

        // R6: the caller's bookedAt, required, and not in the closed period (period-close R14, R15).
        var bookedAt = BookedAtByCustody.Resolve(account.CustodyMode, request.BookedAt, time);
        await ClosedPeriodGuard.EnsureOpenAsync(db, tenant.Id, bookedAt, cancellationToken);

        // Portfolios R18: the trade lock of a holding.
        await PortfolioTradeLock.RejectIfAssignedAsync(db, account.Id, request.Type, cancellationToken);

        var scope = new HandEntryScope(db, tenant, account, customer, request.Type, bookedAt);
        Transaction transaction;
        try
        {
            transaction = await build(scope, cancellationToken);
        }
        catch (DomainException exception)
        {
            throw new ValidationException([new ValidationFailure(string.Empty, exception.Message)]);
        }

        db.Transactions.Add(transaction);
        var body = JsonSerializer.Serialize(new { id = transaction.PublicId });
        db.IdempotencyRecords.Add(IdempotencyRecord.Create(
            tenant.Id,
            key,
            request.Method,
            request.Path,
            hash,
            201,
            body,
            DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(cancellationToken);

        // Backdated entries R18–R21: a ledger replay of each holding the entry touches.
        try
        {
            foreach (var instrumentId in transaction.SecurityLegs.Select(leg => leg.InstrumentId).Distinct())
            {
                var replay = await ledgerReplays.ReplayHoldingAsync(
                    tenant.Id,
                    account.Id,
                    instrumentId,
                    LedgerReplayCause.Entry,
                    currentUser.Person?.Id,
                    cancellationToken,
                    transaction.Id);
                EntryHoldingCheck.EnsureRebuilt(replay.Plan, transaction.Id);
            }
        }
        catch (DomainException exception)
        {
            throw new ValidationException([new ValidationFailure(string.Empty, exception.Message)]);
        }

        // Backdated entries R6–R9: the entry is checked from its own step on; then posting R9 and R17.
        await EntryCashCheck.EnsureAsync(db, tenant.Id, account.Id, transaction.Id, cancellationToken);
        var postedSum = await TransactionCash.SumAsync(db, account.Id, cancellationToken);
        if (postedSum < 0 || (request.Type == TransactionType.CloseOut && postedSum != 0))
        {
            throw new ValidationException([new ValidationFailure(string.Empty, CashBelowZeroMessage)]);
        }

        return new IdempotentResult(201, body);
    }

    /// <summary>The currency catalog, for the decimal places a family checks.</summary>
    public int DecimalPlacesOf(string currency) => catalog.TryGet(currency)?.DecimalPlaces ?? 2;

    private static IdempotentResult ReplayOrConflict(IdempotencyRecord existing, string hash)
    {
        if (!string.Equals(existing.RequestHash, hash, StringComparison.Ordinal))
        {
            throw new IdempotencyConflictException();
        }

        return new IdempotentResult(existing.ResponseStatus, existing.ResponseBody);
    }

    private Task<IdempotencyRecord?> FindRecordAsync(int tenantId, Guid key, CancellationToken cancellationToken) =>
        db.IdempotencyRecords.SingleOrDefaultAsync(
            record => record.TenantId == tenantId && record.Key == key,
            cancellationToken);

    private async Task<Tenant> ResolveTenantAsync(Guid? tenantPublicId, CancellationToken cancellationToken)
    {
        if (currentUser.Role == UserRole.SystemAdmin)
        {
            return await db.Tenants.SingleOrDefaultAsync(row => row.PublicId == tenantPublicId, cancellationToken)
                   ?? throw new NotFoundException("Tenant", tenantPublicId!);
        }

        var tenantId = currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");
        return await db.Tenants.SingleOrDefaultAsync(row => row.Id == tenantId, cancellationToken)
               ?? throw new NotFoundException("Tenant", tenantId);
    }

    private async Task<(Account Account, User Customer)> LoadAccountAsync(
        Guid accountPublicId,
        int tenantId,
        CancellationToken cancellationToken)
    {
        var assignedAdviserId = AccountScope.AssignedAdviserInternalId(currentUser);
        var row = await (
                      from account in db.Accounts
                      join customer in db.Users on account.CustomerId equals customer.Id
                      where account.PublicId == accountPublicId
                            && account.TenantId == tenantId
                            && (assignedAdviserId == null || customer.AdviserId == assignedAdviserId)
                      select new { account, customer }).SingleOrDefaultAsync(cancellationToken)
                  ?? throw new NotFoundException("Account", accountPublicId);
        return (row.account, row.customer);
    }

    private static bool IsUniqueConstraint(ValidationException exception) =>
        exception.Errors.Values.Any(messages => messages.Contains("A unique constraint was violated."));
}
