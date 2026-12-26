using System.Globalization;
using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.AccountClosures;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Orders;
using MyWealthV2.Application.Orders.Commands;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R6 to R10 (docs/features/fund-dealing.md): an application or a redemption of units of a managed fund,
/// which waits for the unit price of its pricing day.</summary>
[Authorize(Policy = Policies.DealingInstructionsPlace)]
public sealed class EnterDealingInstructionCommand : IRequest<IdempotentResult>
{
    public string? Kind { get; init; }

    public Guid? ManagedFundId { get; init; }

    public Guid? AccountId { get; init; }

    /// <summary>The money of an application, or of a redemption of the form <c>Amount</c>.</summary>
    public decimal? Amount { get; init; }

    /// <summary>How a redemption is asked for: <c>Units</c>, <c>Amount</c> or <c>All</c>.</summary>
    public string? Form { get; init; }

    /// <summary>The units of a redemption of the form <c>Units</c>.</summary>
    public decimal? Units { get; init; }

    public string? Memo { get; init; }

    /// <summary>Refused when present (R6): it is dealt at the unit price of its pricing day.</summary>
    public JsonElement? Price { get; init; }

    /// <summary>Refused when present (R6): the platform works it out from the cut-off.</summary>
    public JsonElement? PricingDay { get; init; }

    /// <summary>Refused when present (R6).</summary>
    public JsonElement? BookedAt { get; init; }

    /// <summary>Refused when present (R6).</summary>
    public JsonElement? Status { get; init; }

    /// <summary>Refused when present (R1).</summary>
    public JsonElement? TenantId { get; init; }

    /// <summary>Refused when present (R6).</summary>
    public JsonElement? Id { get; init; }

    public string? IdempotencyKey { get; set; }

    public string? RequestMethod { get; set; }

    public string? RequestPath { get; set; }
}

public class EnterDealingInstructionCommandValidator : AbstractValidator<EnterDealingInstructionCommand>
{
    public const string AmountMessage = "Amount must be greater than 0.";
    public const string UnitsMessage = "Units must be greater than 0.";

    public EnterDealingInstructionCommandValidator()
    {
        RuleFor(command => command.Kind).Must(IsName<DealingInstructionKind>).WithMessage("Kind must be Application or Redemption.");
        RuleFor(command => command.ManagedFundId).NotEmpty();
        RuleFor(command => command.AccountId).NotEmpty();
        RuleFor(command => command.Memo)
            .Must(memo => memo is null || memo.Trim().Length is >= 1 and <= DealingInstruction.MemoMaxLength)
            .WithMessage($"Memo must be 1 to {DealingInstruction.MemoMaxLength} characters.");
        RuleFor(command => command.Price).Must(OrderBodyRules.IsAbsent)
            .WithMessage("Price cannot be set. An instruction is dealt at the unit price of its pricing day.");
        RuleFor(command => command.PricingDay).Must(OrderBodyRules.IsAbsent)
            .WithMessage("PricingDay cannot be set. The cut-off of the fund decides it.");
        RuleFor(command => command.BookedAt).Must(OrderBodyRules.IsAbsent).WithMessage("BookedAt cannot be set.");
        RuleFor(command => command.Status).Must(OrderBodyRules.IsAbsent).WithMessage("Status cannot be set.");
        RuleFor(command => command.TenantId).Must(OrderBodyRules.IsAbsent).WithMessage("TenantId cannot be set.");
        RuleFor(command => command.Id).Must(OrderBodyRules.IsAbsent).WithMessage("Id cannot be set.");
        RuleFor(command => command.IdempotencyKey)
            .Must(key => Guid.TryParse(key, out _))
            .WithMessage("Idempotency-Key is required and must be a UUID.");

        When(command => IsKind(command, DealingInstructionKind.Application), () =>
        {
            RuleFor(command => command.Amount).Must(IsAboveZero).WithMessage(AmountMessage);
            RuleFor(command => command.Form).Null().WithMessage("Form cannot be set on an application.");
            RuleFor(command => command.Units).Null().WithMessage("Units cannot be set on an application. It is entered by amount.");
        });
        When(command => IsKind(command, DealingInstructionKind.Redemption), () =>
        {
            RuleFor(command => command.Form).Must(IsName<RedemptionForm>).WithMessage("Form must be Units, Amount or All.");
            RuleFor(command => command.Units).Must(IsAboveZero).WithMessage(UnitsMessage).When(command => IsForm(command, RedemptionForm.Units));
            RuleFor(command => command.Units).Null().WithMessage("Units can be set only on a redemption of the form Units.")
                .When(command => IsName<RedemptionForm>(command.Form) && !IsForm(command, RedemptionForm.Units));
            RuleFor(command => command.Amount).Must(IsAboveZero).WithMessage(AmountMessage).When(command => IsForm(command, RedemptionForm.Amount));
            RuleFor(command => command.Amount).Null().WithMessage("Amount can be set only on a redemption of the form Amount.")
                .When(command => IsName<RedemptionForm>(command.Form) && !IsForm(command, RedemptionForm.Amount));
        });
    }

    private static bool IsAboveZero(decimal? value) => value is > 0m;

    private static bool IsKind(EnterDealingInstructionCommand command, DealingInstructionKind kind) => Is(command.Kind, kind);

    private static bool IsForm(EnterDealingInstructionCommand command, RedemptionForm form) => Is(command.Form, form);

    private static bool Is<T>(string? value, T name) where T : struct, Enum =>
        string.Equals(value?.Trim(), name.ToString(), StringComparison.OrdinalIgnoreCase);

    /// <summary>A name of the enum, and not one of its numbers.</summary>
    private static bool IsName<T>(string? value) where T : struct, Enum =>
        value is not null && Enum.GetNames<T>().Contains(value.Trim(), StringComparer.OrdinalIgnoreCase);
}

public class EnterDealingInstructionCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<EnterDealingInstructionCommand, IdempotentResult>
{
    public const string SecondRedemptionMessage =
        "A redemption of this account waits for its price. Enter this one after it is dealt, or cancel that one.";

    private const string DefaultPath = "/dealing-instructions";

    public async Task<IdempotentResult> Handle(EnterDealingInstructionCommand request, CancellationToken cancellationToken)
    {
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var key = Guid.Parse(request.IdempotencyKey!);
        var method = request.RequestMethod ?? "POST";
        var path = request.RequestPath ?? DefaultPath;
        var hash = TransactionRequestHash.Compute(method, path, new
        {
            kind = request.Kind?.Trim().ToLowerInvariant(),
            managedFundId = request.ManagedFundId,
            accountId = request.AccountId,
            amount = request.Amount,
            form = request.Form?.Trim().ToLowerInvariant(),
            units = request.Units,
            memo = request.Memo
        });

        IdempotentResult? result = null;
        try
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                if (await FindRecordAsync(tenantId, key, token) is { } existing)
                {
                    result = ReplayOrConflict(existing, hash);
                    return;
                }

                var instruction = await EnterAsync(request, tenantId, token);
                db.DealingInstructions.Add(instruction);
                var body = JsonSerializer.Serialize(new { id = instruction.PublicId });
                db.IdempotencyRecords.Add(IdempotencyRecord.Create(tenantId, key, method, path, hash, 201, body, instruction.EnteredAt));
                await db.SaveChangesAsync(token);
                result = new IdempotentResult(201, body);
            }, cancellationToken);
        }
        catch (ValidationException exception) when (IsUniqueConstraint(exception))
        {
            db.ClearTrackedChanges();
            if (await FindRecordAsync(tenantId, key, cancellationToken) is { } existing)
            {
                return ReplayOrConflict(existing, hash);
            }

            throw;
        }

        return result!;
    }

    private async Task<DealingInstruction> EnterAsync(
        EnterDealingInstructionCommand request, int tenantId, CancellationToken cancellationToken)
    {
        var fund = await FundAsync(tenantId, request.ManagedFundId!.Value, cancellationToken);

        // R1, R8: the Account is in scope, or the whole command is 404.
        var accountId = await AccountScope.Writable(db, currentUser).AsNoTracking()
                            .Where(row => row.PublicId == request.AccountId)
                            .Select(row => (int?)row.Id)
                            .SingleOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException("Account", request.AccountId!.Value);

        // R6: what the instruction reserves is checked under the Account lock, as every posting is.
        await db.LockAccountAsync(accountId, cancellationToken);
        var kind = Enum.Parse<DealingInstructionKind>(request.Kind!.Trim(), ignoreCase: true);
        var account = await AccountAsync(accountId, fund, kind, cancellationToken);

        // R5: by the platform time after the lock, and by the settings as they are now.
        var now = time.GetUtcNow();
        var settings = await db.UnitPricingSettings.AsNoTracking().Where(row => row.ManagedFundId == fund.Id).ToListAsync(cancellationToken);
        var day = DealingRules.PricingDayFor(now, fund.NextDayToPrice, settings);
        var terms = UnitPricingSettings.On(settings, day.PricingDay);
        var byUserId = currentUser.Person?.Id ?? throw new ForbiddenAccessException();
        if (kind == DealingInstructionKind.Application)
        {
            var amount = request.Amount!.Value;
            await EnsureApplicationAsync(fund, account, amount, terms, cancellationToken);
            return DealingInstruction.EnterApplication(fund, account, amount, day, request.Memo, byUserId, now);
        }

        var form = Enum.Parse<RedemptionForm>(request.Form!.Trim(), ignoreCase: true);
        await EnsureRedemptionAsync(fund, account, form, request, terms, cancellationToken);
        return DealingInstruction.EnterRedemption(fund, account, form, request.Units ?? request.Amount, day, request.Memo, byUserId, now);
    }

    /// <summary>R7: an Open fund of the caller's Tenant (else 404) with a unit, whose money has a place to go to and to come
    /// from.</summary>
    private async Task<ManagedFund> FundAsync(int tenantId, Guid fundId, CancellationToken cancellationToken)
    {
        var fund = await db.ManagedFunds.AsNoTracking()
                       .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == fundId, cancellationToken)
                   ?? throw new NotFoundException("Managed fund", fundId);
        const string field = nameof(EnterDealingInstructionCommand.ManagedFundId);
        if (!fund.IsActive)
        {
            throw ManagedFundRules.Error(field, "The fund is closed.");
        }

        if (!fund.HasUnit)
        {
            throw ManagedFundRules.Error(field, "The fund has no unit.");
        }

        var currency = fund.BaseCurrency.Trim();
        if (!await db.Accounts.AnyAsync(
                row => row.ManagedFundId == fund.Id && row.Currency == currency && row.Status == AccountStatus.Open, cancellationToken))
        {
            throw ManagedFundRules.Error(field, $"The fund has no open account in {currency}.");
        }

        if (await PoolAccounts.BankAccountAsync(db, new CustodyPool(tenantId, fund.Id), currency, cancellationToken) is null)
        {
            throw ManagedFundRules.Error(field, $"The fund has no active bank account in {currency}.");
        }

        return await PoolAccounts.BankAccountAsync(db, CustodyPool.OfCustomers(tenantId), currency, cancellationToken) is null
            ? throw ManagedFundRules.Error(field, $"The firm has no active client money account in {currency}.")
            : fund;
    }

    /// <summary>R8: an Open Custodial account of a Customer in the base currency of the fund. An application also needs a
    /// Customer who is not restricted and an account that follows no portfolio, as a buy order does.</summary>
    private async Task<Account> AccountAsync(
        int accountId, ManagedFund fund, DealingInstructionKind kind, CancellationToken cancellationToken)
    {
        const string field = nameof(EnterDealingInstructionCommand.AccountId);
        var account = await db.Accounts.AsNoTracking().SingleAsync(row => row.Id == accountId, cancellationToken);
        if (account.CustomerId is not { } customerId)
        {
            throw ManagedFundRules.Error(field, "Units are held by a customer's account.");
        }

        if (account.CustodyMode != CustodyMode.Custodial)
        {
            throw ManagedFundRules.Error(field, "Units are held on a Custodial account.");
        }

        if (!string.Equals(account.Currency.Trim(), fund.BaseCurrency.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw ManagedFundRules.Error(field, $"{fund.Name} is in {fund.BaseCurrency.Trim()} and this account is in {account.Currency.Trim()}.");
        }

        if (account.Status == AccountStatus.Closed)
        {
            throw ManagedFundRules.Error(string.Empty, OrderChecks.ClosedMessage);
        }

        await AccountClosing.EnsureNotClosingAsync(db, account.Id, cancellationToken);
        var customer = await db.Users.AsNoTracking().SingleAsync(row => row.Id == customerId, cancellationToken);
        if (customer.Status == UserStatus.Disabled)
        {
            throw new TargetDisabledException(
                "user",
                customer.PublicId,
                "User is disabled",
                "Cannot enter a dealing instruction while the customer is disabled. Enable the customer first.");
        }

        if (kind == DealingInstructionKind.Application)
        {
            await CustomerRestrictions.EnsureNotRestrictedAsync(db, customer.Id, "enter an application", cancellationToken);
            await PortfolioTradeLock.RejectIfAssignedAsync(db, account.Id, TransactionType.Buy, cancellationToken);
        }

        return account;
    }

    /// <summary>R9: at least the least application of the pricing day, and at most the cash that can leave the account.</summary>
    private async Task EnsureApplicationAsync(
        ManagedFund fund, Account account, decimal amount, UnitPricingSettings terms, CancellationToken cancellationToken)
    {
        const string field = nameof(EnterDealingInstructionCommand.Amount);
        var currency = fund.BaseCurrency.Trim();
        CashAmountPlaces.EnsureFits(currencies, currency, amount);
        var places = currencies.TryGet(currency)!.DecimalPlaces;
        string Money(decimal value) => $"{value.ToString($"N{places}", CultureInfo.InvariantCulture)} {currency}";
        if (amount < terms.MinimumApplicationAmount)
        {
            throw ManagedFundRules.Error(field, $"The least application for {fund.Name} is {Money(terms.MinimumApplicationAmount)}.");
        }

        // The amount leaves the bank account of the Customers, so it comes from cash that is there.
        var unsettled = await AccountCash.UnsettledAsync(db, account.Id, cancellationToken);
        var withdrawable = Math.Max(0m, await AccountCash.AvailableAsync(db, account.Id, cancellationToken) - unsettled);
        if (amount <= withdrawable)
        {
            return;
        }

        var unpaid = await AccountCash.UnpaidAdvisoryFeeAsync(db, account.Id, cancellationToken);
        var message = $"The account's withdrawable cash is {Money(withdrawable)}."
                      + (unsettled > 0m ? $" {Money(unsettled)} is from sales that have not settled." : string.Empty)
                      + (unpaid > 0m ? $" An advisory fee of {Money(unpaid)} is unpaid." : string.Empty);
        throw ManagedFundRules.Error(field, message);
    }

    /// <summary>R10: units that no other redemption has reserved. One of the form <c>Amount</c> or <c>All</c> waits alone,
    /// since nobody knows yet how many units it takes.</summary>
    private async Task EnsureRedemptionAsync(
        ManagedFund fund,
        Account account,
        RedemptionForm form,
        EnterDealingInstructionCommand request,
        UnitPricingSettings terms,
        CancellationToken cancellationToken)
    {
        const string field = nameof(EnterDealingInstructionCommand.Units);
        if (form == RedemptionForm.Amount)
        {
            CashAmountPlaces.EnsureFits(currencies, fund.BaseCurrency.Trim(), request.Amount!.Value);
        }

        if (request.Units is { } precise && decimal.Round(precise, terms.UnitDecimals) != precise)
        {
            throw ManagedFundRules.Error(field, $"Units can have at most {terms.UnitDecimals} decimal places.");
        }

        var unit = await db.Instruments.AsNoTracking().SingleAsync(row => row.ManagedFundId == fund.Id, cancellationToken);
        var position = await DealingReservations.UnitsAsync(db, account.Id, fund.Id, unit.Id, cancellationToken);
        if (position.Waiting.Any(waiting => waiting.Form != RedemptionForm.Units)
            || (form != RedemptionForm.Units && position.Waiting.Count > 0))
        {
            throw ManagedFundRules.Error(string.Empty, SecondRedemptionMessage);
        }

        if (position.Available < (request.Units ?? 0m) || position.Available <= 0m)
        {
            throw ManagedFundRules.Error(
                form == RedemptionForm.Units ? field : string.Empty,
                $"The account has {position.Available.ToString("#,0.########", CultureInfo.InvariantCulture)} {unit.Symbol} available to redeem.");
        }
    }

    private static IdempotentResult ReplayOrConflict(IdempotencyRecord existing, string hash) =>
        string.Equals(existing.RequestHash, hash, StringComparison.Ordinal)
            ? new IdempotentResult(existing.ResponseStatus, existing.ResponseBody)
            : throw new IdempotencyConflictException();

    private Task<IdempotencyRecord?> FindRecordAsync(int tenantId, Guid key, CancellationToken cancellationToken) =>
        db.IdempotencyRecords.SingleOrDefaultAsync(record => record.TenantId == tenantId && record.Key == key, cancellationToken);

    private static bool IsUniqueConstraint(ValidationException exception) =>
        exception.Errors.Values.Any(messages => messages.Contains("A unique constraint was violated."));
}
