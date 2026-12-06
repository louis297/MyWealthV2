using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Transactions.Commands.CreateShareChange;

/// <summary>
/// Transaction-create-routes R18: a hand <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> on an External account
/// (<c>POST /transactions/split</c>, <c>/bonus</c>, <c>/scrip</c>). <see cref="Quantity"/> is the new total quantity of
/// the holding from <c>bookedAt</c> (backdated-entries R14); the total cost does not change. A member the body does not
/// have is refused (R3).
/// </summary>
[Authorize(Policy = Policies.TransactionsCreate)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateShareChangeCommand : HandEntryCommand
{
    public Guid InstrumentId { get; init; }

    /// <summary>The new total quantity of the holding from <c>bookedAt</c>.</summary>
    public decimal? Quantity { get; init; }
}

public class CreateShareChangeCommandValidator : AbstractValidator<CreateShareChangeCommand>
{
    public CreateShareChangeCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        HandEntryRules.AddCommon(this, currentUser, time);
        RuleFor(command => command.InstrumentId).NotEmpty();
        RuleFor(command => command.Quantity)
            .Must(quantity => quantity is > 0m)
            .WithMessage(HandEntryRules.QuantityAboveZeroMessage);
    }
}

public class CreateShareChangeCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<CreateShareChangeCommand, IdempotentResult>
{
    public Task<IdempotentResult> Handle(CreateShareChangeCommand request, CancellationToken cancellationToken) =>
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
                    request.InstrumentId, nameof(CreateShareChangeCommand.InstrumentId), token);
                // Backdated entries R14: the new total is the quantity of the holding from the entry's bookedAt.
                var held = await scope.HeldAsync(instrument.Id, request.Quantity!.Value, token);
                return Transaction.PostSplit(
                    scope.Tenant.Id,
                    scope.Account.Id,
                    scope.Account.Type,
                    scope.Type,
                    instrument.Id,
                    request.Quantity.Value,
                    instrument.QuoteCurrency,
                    scope.BookedAt,
                    request.Memo,
                    request.Reference,
                    TransactionSource.Manual,
                    held.Quantity,
                    held.Cost);
            },
            cancellationToken);
}
