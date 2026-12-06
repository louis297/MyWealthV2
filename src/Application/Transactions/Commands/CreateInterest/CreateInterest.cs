using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions.Commands.CreateInterest;

/// <summary>
/// Transaction-create-routes R13: a hand <c>Interest</c> on an External account (<c>POST /transactions/interest</c>).
/// The amount is signed and not 0 (posting R20); with at least one tax an outside payer withheld it is the gross, above 0
/// (external-income R22). A member the body does not have is refused (R3).
/// </summary>
[Authorize(Policy = Policies.TransactionsCreate)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateInterestCommand : HandEntryCommand
{
    public decimal? Amount { get; init; }

    public List<EnteredTaxBody>? Taxes { get; init; }

    protected override TransactionType? FixedType => TransactionType.Interest;
}

public class CreateInterestCommandValidator : AbstractValidator<CreateInterestCommand>
{
    public CreateInterestCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        HandEntryRules.AddCommon(this, currentUser, time);
        RuleFor(command => command.Amount)
            .Must(amount => amount is not null and not 0m)
            .WithMessage("Amount cannot be 0.");
        // External income R5–R8, R22: the taxes, and with one the amount is the gross, above 0.
        EnteredTaxRules.Add(this, command => command.Taxes);
        RuleFor(command => command.Amount)
            .Must(amount => amount is > 0m)
            .When(command => command.Taxes is { Count: > 0 } && command.Amount is not null and not 0m)
            .WithMessage(Transaction.InterestWithTaxNeedsGrossMessage);
        RuleFor(command => command.Taxes)
            .Must((command, rows) => EnteredTaxBody.Parse(rows) is not { } taxes
                                     || EnteredTaxes.RefusalOf(taxes) is not null
                                     || !EnteredTaxes.AboveGross(taxes.Select(tax => tax.Amount), command.Amount!.Value))
            .When(command => command.Taxes is { Count: > 0 } && command.Amount is > 0m)
            .WithMessage(EnteredTaxes.AboveGrossMessage);
    }
}

public class CreateInterestCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<CreateInterestCommand, IdempotentResult>
{
    public Task<IdempotentResult> Handle(CreateInterestCommand request, CancellationToken cancellationToken) =>
        new HandEntry(db, currentUser, catalog, time, ledgerReplays).PostAsync(
            HandEntryRules.RequestOf(request),
            new
            {
                accountId = request.AccountId,
                amount = request.Amount,
                // External income R24: the taxes are in the hash.
                taxes = request.Taxes?.Select(tax => new { kind = tax.Kind, ratePercent = tax.RatePercent, amount = tax.Amount }),
                bookedAt = request.BookedAt?.ToString("o"),
                memo = request.Memo,
                reference = request.Reference,
                tenantId = request.TenantId
            },
            async (scope, token) =>
            {
                var currency = Money.Create(0m, scope.Account.Currency).Currency;
                CashAmountPlaces.EnsureFits(catalog, currency, request.Amount!.Value);
                // External income R22: each tax amount fits the Account currency's decimal places.
                var taxes = EnteredTaxBody.Parse(request.Taxes)!;
                if (taxes.Count > 0)
                {
                    var places = catalog.TryGet(currency)?.DecimalPlaces ?? 2;
                    if (EnteredTaxRules.DecimalPlaceFailures(taxes, places) is { Count: > 0 } failures)
                    {
                        throw new ValidationException(failures);
                    }

                    return Transaction.PostEnteredInterest(
                        scope.Tenant.Id,
                        scope.Account.Id,
                        scope.Account.Currency,
                        request.Amount.Value,
                        taxes,
                        scope.BookedAt,
                        request.Memo,
                        request.Reference,
                        TransactionSource.Manual);
                }

                return Transaction.Post(
                    scope.Tenant.Id,
                    scope.Account.Id,
                    TransactionType.Interest,
                    request.Amount.Value,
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
