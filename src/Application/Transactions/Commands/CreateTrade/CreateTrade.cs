using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions.Commands.CreateTrade;

/// <summary>
/// Transaction-create-routes R14, R15: a hand <c>Buy</c> or <c>Sell</c> on an External account
/// (<c>POST /transactions/buy</c>, <c>/sell</c>), with the caller's executed price, fee and FX rate
/// (external-caller-numbers R5–R10). A member the body does not have is refused (R3).
/// </summary>
[Authorize(Policy = Policies.TransactionsCreate)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateTradeCommand : HandEntryCommand
{
    public Guid InstrumentId { get; init; }

    public decimal? Quantity { get; init; }

    /// <summary>The price per unit at which the trade was filled, in the Instrument's quote currency.</summary>
    public decimal? Price { get; init; }

    /// <summary>The brokerage the outside broker charged, in the quote currency.</summary>
    public decimal? Fee { get; init; }

    /// <summary>Account currency per 1 quote currency, when they differ.</summary>
    public decimal? FxRate { get; init; }
}

public class CreateTradeCommandValidator : AbstractValidator<CreateTradeCommand>
{
    internal const string PriceRequiredMessage = "Price is required on an External account. Enter the executed price.";

    public CreateTradeCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        HandEntryRules.AddCommon(this, currentUser, time);
        RuleFor(command => command.InstrumentId).NotEmpty();
        RuleFor(command => command.Quantity)
            .Must(quantity => quantity is > 0m)
            .WithMessage(HandEntryRules.QuantityAboveZeroMessage);
        RuleFor(command => command.Price)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage(PriceRequiredMessage)
            .GreaterThan(0).WithMessage("Price must be greater than 0.")
            .Must(price => FxConversionPricing.FitsDecimalPlaces(price!.Value, 8))
            .WithMessage("Price can have at most 8 decimal places.");
        RuleFor(command => command.Fee)
            .GreaterThanOrEqualTo(0).WithMessage("Fee cannot be negative.")
            .When(command => command.Fee is not null);
        RuleFor(command => command.FxRate)
            .GreaterThan(0).WithMessage("FxRate must be greater than 0.")
            .Must(rate => FxConversionPricing.FitsDecimalPlaces(rate!.Value, 8))
            .WithMessage("FxRate can have at most 8 decimal places.")
            .When(command => command.FxRate is not null);
    }
}

public class CreateTradeCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<CreateTradeCommand, IdempotentResult>
{
    public Task<IdempotentResult> Handle(CreateTradeCommand request, CancellationToken cancellationToken)
    {
        var entry = new HandEntry(db, currentUser, catalog, time, ledgerReplays);
        return entry.PostAsync(
            HandEntryRules.RequestOf(request),
            new
            {
                accountId = request.AccountId,
                instrumentId = request.InstrumentId,
                quantity = request.Quantity,
                price = request.Price,
                fee = request.Fee,
                fxRate = request.FxRate,
                bookedAt = request.BookedAt?.ToString("o"),
                memo = request.Memo,
                reference = request.Reference,
                tenantId = request.TenantId
            },
            (scope, token) => BuildAsync(request, scope, token),
            cancellationToken);
    }

    /// <summary>External caller numbers R5–R10: no stored price, rate or trade fee schedule is read.</summary>
    private async Task<Transaction> BuildAsync(CreateTradeCommand request, HandEntryScope scope, CancellationToken cancellationToken)
    {
        var instrument = await scope.ActiveInstrumentAsync(
            request.InstrumentId, nameof(CreateTradeCommand.InstrumentId), cancellationToken);
        var quantity = request.Quantity!.Value;
        var quote = instrument.QuoteCurrency.Trim().ToUpperInvariant();
        var quoteDecimalPlaces = catalog.TryGet(quote)?.DecimalPlaces ?? 2;
        var held = await scope.HeldAsync(instrument.Id, quantity, cancellationToken);

        var bookingCurrency = Money.Create(0m, scope.Account.Currency).Currency;
        var crossCurrency = !string.Equals(quote, bookingCurrency, StringComparison.Ordinal);
        var failures = new List<ValidationFailure>();
        if (request.Fee is { } fee && !FxConversionPricing.FitsDecimalPlaces(fee, quoteDecimalPlaces))
        {
            failures.Add(new ValidationFailure(
                nameof(CreateTradeCommand.Fee), $"Fee can have at most {quoteDecimalPlaces} decimal places."));
        }

        if (crossCurrency && request.FxRate is null)
        {
            failures.Add(new ValidationFailure(
                nameof(CreateTradeCommand.FxRate),
                "FxRate is required when the instrument currency differs from the account currency."));
        }
        else if (!crossCurrency && request.FxRate is not null)
        {
            failures.Add(new ValidationFailure(
                nameof(CreateTradeCommand.FxRate),
                "FxRate cannot be set when the instrument currency is the account currency."));
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var price = Money.Create(request.Price!.Value, quote);
        var fxRate = request.FxRate ?? 1m;
        var appliedRate = crossCurrency
            ? AppliedFxRate.Create(
                quote, bookingCurrency, fxRate, FxConversionPricing.DateOf(scope.BookedAt), AppliedFxRate.CallerSource)
            : null;
        var currentCashSum = await scope.CashSumAsync(cancellationToken);
        return scope.Type == TransactionType.Buy
            ? Transaction.PostBuy(
                scope.Tenant.Id,
                scope.Account.Id,
                scope.Account.Type,
                bookingCurrency,
                instrument.Id,
                quantity,
                price,
                fxRate,
                scope.BookedAt,
                request.Memo,
                request.Reference,
                TransactionSource.Manual,
                currentCashSum,
                feeSchedule: null,
                quoteDecimalPlaces,
                request.Fee,
                appliedRate)
            : Transaction.PostSell(
                scope.Tenant.Id,
                scope.Account.Id,
                scope.Account.Type,
                bookingCurrency,
                instrument.Id,
                quantity,
                price,
                fxRate,
                scope.BookedAt,
                request.Memo,
                request.Reference,
                TransactionSource.Manual,
                currentCashSum,
                held.Quantity,
                held.Cost,
                feeSchedule: null,
                quoteDecimalPlaces,
                request.Fee,
                appliedRate);
    }
}
