using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Transactions.Commands.CreateCashEntry;

/// <summary>
/// Transaction-create-routes R11, R12, R19, R21: a hand entry of one amount on an External account, on the route of
/// its type (<c>transfer-in</c>, <c>transfer-out</c>, <c>opening</c>, <c>close-out</c>). The amount is above 0; the
/// route gives the direction. A member the body does not have is refused (R3).
/// </summary>
[Authorize(Policy = Policies.TransactionsCreate)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateCashEntryCommand : HandEntryCommand
{
    public decimal? Amount { get; init; }
}

public class CreateCashEntryCommandValidator : AbstractValidator<CreateCashEntryCommand>
{
    public CreateCashEntryCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        HandEntryRules.AddCommon(this, currentUser, time);
        RuleFor(command => command.Amount)
            .Must(amount => amount is > 0m)
            .WithMessage(HandEntryRules.AmountAboveZeroMessage);
    }
}

public class CreateCashEntryCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<CreateCashEntryCommand, IdempotentResult>
{
    public Task<IdempotentResult> Handle(CreateCashEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = new HandEntry(db, currentUser, catalog, time, ledgerReplays);
        return entry.PostAsync(
            HandEntryRules.RequestOf(request),
            new
            {
                accountId = request.AccountId,
                amount = request.Amount,
                bookedAt = request.BookedAt?.ToString("o"),
                memo = request.Memo,
                reference = request.Reference,
                tenantId = request.TenantId
            },
            async (scope, token) =>
            {
                // R21: a close-out is exempt from the decimal places (ledger-write-guards Decision 5).
                if (scope.Type != TransactionType.CloseOut)
                {
                    CashAmountPlaces.EnsureFits(
                        catalog, Money.Create(0m, scope.Account.Currency).Currency, request.Amount!.Value);
                }

                // R12, R21: the route gives the direction; the server books cash out.
                var signed = scope.Type is TransactionType.TransferOut or TransactionType.CloseOut
                    ? -request.Amount!.Value
                    : request.Amount!.Value;
                return Transaction.Post(
                    scope.Tenant.Id,
                    scope.Account.Id,
                    scope.Type,
                    signed,
                    scope.Account.Currency,
                    scope.BookedAt,
                    request.Memo,
                    request.Reference,
                    TransactionSource.Manual,
                    await scope.CashSumAsync(token),
                    await scope.TransactionCountAsync(token));
            },
            cancellationToken);
    }
}
