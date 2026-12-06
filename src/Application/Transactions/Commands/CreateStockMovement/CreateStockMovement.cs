using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Transactions.Commands.CreateStockMovement;

/// <summary>
/// Transaction-create-routes R16: a hand <c>StockIn</c> on an External account (<c>POST /transactions/stock-in</c>),
/// at the caller's cost. A member the body does not have is refused (R3).
/// </summary>
[Authorize(Policy = Policies.TransactionsCreate)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateStockInCommand : HandEntryCommand
{
    public Guid InstrumentId { get; init; }

    public decimal? Quantity { get; init; }

    /// <summary>The total cost of the quantity, in the Instrument's quote currency.</summary>
    public decimal? Cost { get; init; }

    protected override TransactionType? FixedType => TransactionType.StockIn;
}

/// <summary>
/// Transaction-create-routes R17: a hand <c>StockOut</c> on an External account (<c>POST /transactions/stock-out</c>).
/// It has no cost: the cost that leaves comes from the holding at the entry's place.
/// </summary>
[Authorize(Policy = Policies.TransactionsCreate)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateStockOutCommand : HandEntryCommand
{
    public Guid InstrumentId { get; init; }

    public decimal? Quantity { get; init; }

    protected override TransactionType? FixedType => TransactionType.StockOut;
}

public class CreateStockInCommandValidator : AbstractValidator<CreateStockInCommand>
{
    public CreateStockInCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        HandEntryRules.AddCommon(this, currentUser, time);
        RuleFor(command => command.InstrumentId).NotEmpty();
        RuleFor(command => command.Quantity)
            .Must(quantity => quantity is > 0m)
            .WithMessage(HandEntryRules.QuantityAboveZeroMessage);
        RuleFor(command => command.Cost)
            .Must(cost => cost is >= 0m)
            .WithMessage("Cost is required and cannot be negative.");
    }
}

public class CreateStockOutCommandValidator : AbstractValidator<CreateStockOutCommand>
{
    public CreateStockOutCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        HandEntryRules.AddCommon(this, currentUser, time);
        RuleFor(command => command.InstrumentId).NotEmpty();
        RuleFor(command => command.Quantity)
            .Must(quantity => quantity is > 0m)
            .WithMessage(HandEntryRules.QuantityAboveZeroMessage);
    }
}

public class CreateStockMovementCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<CreateStockInCommand, IdempotentResult>, IRequestHandler<CreateStockOutCommand, IdempotentResult>
{
    public Task<IdempotentResult> Handle(CreateStockInCommand request, CancellationToken cancellationToken) =>
        new HandEntry(db, currentUser, catalog, time, ledgerReplays).PostAsync(
            HandEntryRules.RequestOf(request),
            new
            {
                accountId = request.AccountId,
                instrumentId = request.InstrumentId,
                quantity = request.Quantity,
                cost = request.Cost,
                bookedAt = request.BookedAt?.ToString("o"),
                memo = request.Memo,
                reference = request.Reference,
                tenantId = request.TenantId
            },
            async (scope, token) =>
            {
                var instrument = await scope.ActiveInstrumentAsync(
                    request.InstrumentId, nameof(CreateStockInCommand.InstrumentId), token);
                // Backdated entries R12, R13: the holding's walk is checked at the entry's place.
                await scope.HeldAsync(instrument.Id, request.Quantity!.Value, token);
                return Transaction.PostStockIn(
                    scope.Tenant.Id,
                    scope.Account.Id,
                    scope.Account.Type,
                    instrument.Id,
                    request.Quantity.Value,
                    request.Cost!.Value,
                    instrument.QuoteCurrency.Trim(),
                    scope.BookedAt,
                    request.Memo,
                    request.Reference,
                    TransactionSource.Manual);
            },
            cancellationToken);

    public Task<IdempotentResult> Handle(CreateStockOutCommand request, CancellationToken cancellationToken) =>
        new HandEntry(db, currentUser, catalog, time, ledgerReplays).PostAsync(
            HandEntryRules.RequestOf(request),
            new
            {
                accountId = request.AccountId,
                instrumentId = request.InstrumentId,
                quantity = request.Quantity,
                bookedAt = request.BookedAt?.ToString("o"),
                memo = request.Memo,
                reference = request.Reference,
                tenantId = request.TenantId
            },
            async (scope, token) =>
            {
                var instrument = await scope.ActiveInstrumentAsync(
                    request.InstrumentId, nameof(CreateStockOutCommand.InstrumentId), token);
                var held = await scope.HeldAsync(instrument.Id, request.Quantity!.Value, token);
                return Transaction.PostStockOut(
                    scope.Tenant.Id,
                    scope.Account.Id,
                    scope.Account.Type,
                    instrument.Id,
                    request.Quantity.Value,
                    instrument.QuoteCurrency.Trim(),
                    scope.BookedAt,
                    request.Memo,
                    request.Reference,
                    TransactionSource.Manual,
                    held.Quantity,
                    held.Cost);
            },
            cancellationToken);
}
