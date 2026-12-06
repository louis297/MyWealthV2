using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.ValueObjects;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions.Commands.CreateTransaction;

[Authorize(Policy = Policies.TransactionsCreate)]
public class CreateTransactionCommand : IRequest<IdempotentResult>
{
    public Guid? TenantId { get; init; }

    public Guid AccountId { get; init; }

    public string? Type { get; init; }

    public decimal? Amount { get; init; }

    public DateTimeOffset? BookedAt { get; init; }

    public string? Memo { get; init; }

    public string? Reference { get; init; }

    public string? Currency { get; init; }

    public string? IdempotencyKey { get; set; }

    public string? RequestMethod { get; set; }

    public string? RequestPath { get; set; }
    
    public List<OpeningHoldingSecurity>? Security { get; init; }

    public OpeningHoldingsCash? Cash { get; init; }

    public decimal? Ratio { get; init; }

    /// <summary>
    /// The brokerage the outside broker charged on an External <c>Buy</c> / <c>Sell</c>, in the instrument's quote
    /// currency (external-caller-numbers R6). Refused on a Custodial account, where the server computes it (trade-fees R14).
    /// </summary>
    public decimal? Fee { get; init; }

    /// <summary>
    /// Account currency per 1 quote currency on an External <c>Buy</c> / <c>Sell</c> across currencies
    /// (external-caller-numbers R7). Refused on a Custodial account.
    /// </summary>
    public decimal? FxRate { get; init; }

    /// <summary>
    /// The taxes an outside payer withheld from a hand <c>Interest</c> on an External account (external-income R22);
    /// <see cref="Amount"/> is then the gross. Refused on every other type (R9).
    /// </summary>
    public List<EnteredTaxBody>? Taxes { get; init; }

    public sealed class OpeningHoldingSecurity
    {
        public Guid InstrumentId { get; init; }

        public decimal Quantity { get; init; }

        public decimal? Cost { get; init; }

        public decimal? Price { get; init; }

        public decimal? Ratio { get; init; }
    }

    public sealed class OpeningHoldingsCash
    {
        public decimal? Amount { get; init; }

        public string? Currency { get; init; }
    }
}

public class CreateTransactionCommandValidator : AbstractValidator<CreateTransactionCommand>
{
    internal const string FeeRefusedMessage =
        "Fee cannot be set. Brokerage is added by the server from the trade fee schedule.";

    private static readonly string[] CashTypes = ["TransferIn", "TransferOut", "Interest", "CloseOut", "Opening"];
    private static readonly string[] PricedTypes = ["Buy", "Sell"];
    private static readonly string[] AllowedTypes =
    [
        "TransferIn", "TransferOut", "Interest", "CloseOut", "Opening", "OpeningHoldings",
        "Buy", "Sell", "StockIn", "StockOut", "Split", "Bonus", "Scrip"
    ];

    public CreateTransactionCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        RuleFor(command => command.AccountId).NotEmpty();
        When(command => !PricedTypes.Contains(command.Type ?? ""), () =>
        {
            RuleFor(command => command.Fee)
                .Null()
                .WithMessage(FeeRefusedMessage);
            RuleFor(command => command.FxRate)
                .Null()
                .WithMessage("FxRate can only be set on a buy or sell.");
        });
        // External income R10: a hand Dividend has its own route, POST /transactions/dividend.
        RuleFor(command => command.Type)
            .Must(type => type is not null && AllowedTypes.Contains(type))
            .When(command => command.Type != nameof(TransactionType.Fee))
            .WithMessage("Type must be TransferIn, TransferOut, Interest, CloseOut, Opening, OpeningHoldings, Buy, Sell, StockIn, StockOut, Split, Bonus, or Scrip.");
        // Advisory-fee-collection R14: a fee is refused on both custody modes, with the message of the matrix.
        RuleFor(command => command.Type)
            .Must(type => type != nameof(TransactionType.Fee))
            .WithMessage(CustodyRules.FeeMessage);
        RuleFor(command => command.BookedAt).NotInTheFuture(time);
        RuleFor(command => command.Memo)
            .Must(memo => memo is null || memo.Trim().Length is >= 1 and <= 200)
            .WithMessage("Memo must be 1 to 200 characters.");
        RuleFor(command => command.Reference)
            .Must(reference => string.IsNullOrWhiteSpace(reference) || reference.Trim().Length <= 100)
            .WithMessage("Reference must be at most 100 characters.");
        RuleFor(command => command.IdempotencyKey)
            .Must(key => Guid.TryParse(key, out _))
            .WithMessage("Idempotency-Key is required and must be a UUID.");
        
        When(command => command.Type == "OpeningHoldings", () =>
        {
            RuleFor(command => command.Security)
                .NotEmpty()
                .WithMessage("Security must contain at least one leg.");
            RuleFor(command => command.Amount)
                .Null()
                .WithMessage("Amount cannot be set on OpeningHoldings.");
            RuleFor(command => command.Currency)
                .Null()
                .WithMessage("Currency cannot be set on OpeningHoldings.");
            RuleFor(command => command.Cash)
                .Null()
                .WithMessage("Cash cannot be set on OpeningHoldings.");
            RuleForEach(command => command.Security).ChildRules(leg =>
            {
                leg.RuleFor(item => item.InstrumentId).NotEmpty();
                leg.RuleFor(item => item.Quantity).GreaterThan(0);
                leg.RuleFor(item => item.Cost).NotNull().GreaterThanOrEqualTo(0);
                leg.RuleFor(item => item.Price).Null();
            });
        });

        When(command => PricedTypes.Contains(command.Type ?? ""), () =>
        {
            RuleFor(command => command.Amount).Null().WithMessage("Amount cannot be set on a buy or sell.");
            RuleFor(command => command.Currency).Null().WithMessage("Currency cannot be set on a buy or sell.");
            RuleFor(command => command.Cash).Null().WithMessage("Cash cannot be set on a buy or sell.");
            RuleFor(command => command.Security)
                .Must(security => security is { Count: 1 })
                .WithMessage("Security must contain exactly one leg.");
            RuleForEach(command => command.Security).ChildRules(leg =>
            {
                leg.RuleFor(item => item.InstrumentId).NotEmpty();
                leg.RuleFor(item => item.Quantity).GreaterThan(0);
                leg.RuleFor(item => item.Cost).Null().WithMessage("Cost cannot be set on a buy or sell.");
                // External caller numbers R5: the shape of the executed price; whether it is required or refused
                // depends on the custody mode, which the handler checks.
                leg.RuleFor(item => item.Price)
                    .GreaterThan(0).WithMessage("Price must be greater than 0.")
                    .Must(price => FxConversionPricing.FitsDecimalPlaces(price!.Value, 8))
                    .WithMessage("Price can have at most 8 decimal places.")
                    .When(item => item.Price is not null);
            });
            RuleFor(command => command.Fee)
                .GreaterThanOrEqualTo(0).WithMessage("Fee cannot be negative.")
                .When(command => command.Fee is not null);
            RuleFor(command => command.FxRate)
                .GreaterThan(0).WithMessage("FxRate must be greater than 0.")
                .Must(rate => FxConversionPricing.FitsDecimalPlaces(rate!.Value, 8))
                .WithMessage("FxRate can have at most 8 decimal places.")
                .When(command => command.FxRate is not null);
        });

        When(command => command.Type is "StockIn" or "StockOut", () =>
        {
            RuleFor(command => command.Amount).Null().WithMessage("Amount cannot be set on a stock movement.");
            RuleFor(command => command.Currency).Null().WithMessage("Currency cannot be set on a stock movement.");
            RuleFor(command => command.Cash).Null().WithMessage("Cash cannot be set on a stock movement.");
            RuleFor(command => command.Security)
                .Must(security => security is { Count: 1 })
                .WithMessage("Security must contain exactly one leg.");
            RuleForEach(command => command.Security).ChildRules(leg =>
            {
                leg.RuleFor(item => item.InstrumentId).NotEmpty();
                leg.RuleFor(item => item.Quantity).GreaterThan(0);
                leg.RuleFor(item => item.Price).Null().WithMessage("Price cannot be set on a stock movement.");
            });
        });

        When(command => command.Type == "StockIn", () =>
        {
            RuleForEach(command => command.Security).ChildRules(leg =>
                leg.RuleFor(item => item.Cost).NotNull().GreaterThanOrEqualTo(0));
        });

        When(command => command.Type == "StockOut", () =>
        {
            RuleForEach(command => command.Security).ChildRules(leg =>
                leg.RuleFor(item => item.Cost).Null().WithMessage("Cost cannot be set on a stock out."));
        });

        When(command => command.Type is "Split" or "Bonus" or "Scrip", () =>
        {
            RuleFor(command => command.Amount).Null().WithMessage("Amount cannot be set on a split, bonus, or scrip.");
            RuleFor(command => command.Currency).Null().WithMessage("Currency cannot be set on a split, bonus, or scrip.");
            RuleFor(command => command.Cash).Null().WithMessage("Cash cannot be set on a split, bonus, or scrip.");
            RuleFor(command => command.Ratio).Null().WithMessage("Ratio cannot be set on a split, bonus, or scrip.");
            RuleFor(command => command.Security)
                .Must(security => security is { Count: 1 })
                .WithMessage("Security must contain exactly one leg.");
            RuleForEach(command => command.Security).ChildRules(leg =>
            {
                leg.RuleFor(item => item.InstrumentId).NotEmpty();
                leg.RuleFor(item => item.Quantity).GreaterThan(0);
                leg.RuleFor(item => item.Cost).Null().WithMessage("Cost cannot be set on a split, bonus, or scrip.");
                leg.RuleFor(item => item.Price).Null().WithMessage("Price cannot be set on a split, bonus, or scrip.");
                leg.RuleFor(item => item.Ratio).Null().WithMessage("Ratio cannot be set on a split, bonus, or scrip.");
            });
        });

        // External income R9, R22: taxes on a hand Interest only; with a tax the amount is the gross, above 0.
        When(command => command.Type == nameof(TransactionType.Interest), () =>
        {
            EnteredTaxRules.Add(this, command => command.Taxes);
            RuleFor(command => command.Amount)
                .Must(amount => amount is > 0m)
                .When(command => command.Taxes is { Count: > 0 } && command.Amount is not null)
                .WithMessage(Domain.Entities.Transaction.InterestWithTaxNeedsGrossMessage);
            RuleFor(command => command.Taxes)
                .Must((command, rows) => EnteredTaxBody.Parse(rows) is not { } taxes
                                         || EnteredTaxes.RefusalOf(taxes) is not null
                                         || !EnteredTaxes.AboveGross(taxes.Select(tax => tax.Amount), command.Amount!.Value))
                .When(command => command.Taxes is { Count: > 0 } && command.Amount is > 0m)
                .WithMessage(EnteredTaxes.AboveGrossMessage);
        }).Otherwise(() =>
        {
            RuleFor(command => command.Taxes)
                .Must(rows => rows is null || rows.Count == 0)
                .WithMessage("Taxes can be set on Interest only.");
        });

        When(command => CashTypes.Contains(command.Type ?? ""), () =>
        {
            RuleFor(command => command.Amount).NotNull();
            RuleFor(command => command.Security)
                .Must(security => security is null || security.Count == 0)
                .WithMessage("Security cannot be set on a cash transaction.");
        });

        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(command => command.TenantId)
                .NotEmpty()
                .WithMessage("TenantId is required.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(command => command.TenantId)
                .Must(tenantId => tenantId is null)
                .WithMessage("TenantId cannot be set.");
        });
    }
}

public class CreateTransactionCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<CreateTransactionCommand, IdempotentResult>
{
    private const string PriceKey = "Security[0].Price";

    public Task<IdempotentResult> Handle(CreateTransactionCommand request, CancellationToken cancellationToken)
    {
        var hashBody = new
        {
            accountId = request.AccountId,
            type = request.Type,
            amount = request.Amount,
            bookedAt = request.BookedAt?.ToString("o"),
            memo = request.Memo,
            reference = request.Reference,
            currency = request.Currency,
            tenantId = request.TenantId,
            ratio = request.Ratio,
            fee = request.Fee,
            fxRate = request.FxRate,
            // External income R24.
            taxes = request.Taxes?.Select(tax => new { kind = tax.Kind, ratePercent = tax.RatePercent, amount = tax.Amount }),
            security = request.Security?.Select(leg => new
            {
                instrumentId = leg.InstrumentId,
                quantity = leg.Quantity,
                cost = leg.Cost,
                price = leg.Price,
                ratio = leg.Ratio
            })
        };
        var entry = new HandEntry(db, currentUser, catalog, time, ledgerReplays);
        return entry.PostAsync(
            new HandEntryRequest(
                request.TenantId,
                request.AccountId,
                Enum.Parse<TransactionType>(request.Type!),
                request.BookedAt,
                request.IdempotencyKey,
                request.RequestMethod ?? "POST",
                request.RequestPath ?? "/transactions",
                nameof(CreateTransactionCommand.Type)),
            hashBody,
            (scope, token) => BuildAsync(request, scope, token),
            cancellationToken);
    }

    private async Task<Domain.Entities.Transaction> BuildAsync(
        CreateTransactionCommand request,
        HandEntryScope scope,
        CancellationToken cancellationToken)
    {
        var type = scope.Type;
        var currency = scope.Account.Currency;
        if (request.Currency is not null)
        {
            var requested = Money.Create(0m, request.Currency).Currency;
            var accountCurrency = Money.Create(0m, currency).Currency;
            if (!string.Equals(requested, accountCurrency, StringComparison.Ordinal))
            {
                throw new ValidationException([
                    new ValidationFailure(nameof(CreateTransactionCommand.Currency), "Currency must match the account currency.")
                ]);
            }

            currency = accountCurrency;
        }

        // CloseOut is exempt: its amount must equal the cash SUM, which a Buy or Sell can leave with
        // more decimals than the currency has (fixes/ledger-write-guards.md Decision 5).
        if (type is TransactionType.TransferIn or TransactionType.TransferOut
            or TransactionType.Interest or TransactionType.Opening)
        {
            CashAmountPlaces.EnsureFits(catalog, Money.Create(0m, currency).Currency, request.Amount!.Value);
        }

        // External income R22: each tax amount fits the Account currency's decimal places.
        var enteredTaxes = type == TransactionType.Interest ? EnteredTaxBody.Parse(request.Taxes)! : [];
        if (enteredTaxes.Count > 0)
        {
            var places = catalog.TryGet(Money.Create(0m, currency).Currency)?.DecimalPlaces ?? 2;
            if (EnteredTaxRules.DecimalPlaceFailures(enteredTaxes, places) is { Count: > 0 } failures)
            {
                throw new ValidationException(failures);
            }
        }

        var currentSum = await scope.CashSumAsync(cancellationToken);
        var existingCount = await scope.TransactionCountAsync(cancellationToken);
        if (type == TransactionType.OpeningHoldings)
        {
            var legs = new List<OpeningSecurityLeg>();
            foreach (var item in request.Security!)
            {
                var instrument = await scope.ActiveInstrumentAsync(
                    item.InstrumentId, nameof(CreateTransactionCommand.Security), cancellationToken);
                legs.Add(OpeningSecurityLeg.Create(
                    instrument.Id, item.Quantity, item.Cost!.Value, instrument.QuoteCurrency.Trim()));
            }

            var instrumentIds = legs.Select(leg => leg.InstrumentId).ToList();
            var alreadyOpened = await (
                from securityLeg in db.TransactionSecurityLegs
                where securityLeg.AccountId == scope.Account.Id
                      && instrumentIds.Contains(securityLeg.InstrumentId)
                select securityLeg.Id).AnyAsync(cancellationToken);
            if (alreadyOpened)
            {
                throw new ValidationException([
                    new ValidationFailure(
                        nameof(CreateTransactionCommand.Security),
                        "OpeningHoldings must be the first security activity for that instrument.")
                ]);
            }

            return Domain.Entities.Transaction.PostOpeningHoldings(
                scope.Tenant.Id,
                scope.Account.Id,
                scope.Account.Type,
                scope.BookedAt,
                request.Memo,
                request.Reference,
                TransactionSource.Manual,
                legs);
        }

        if (type is TransactionType.Buy or TransactionType.Sell)
        {
            return await PostTradeAsync(request, scope, currency, currentSum, cancellationToken);
        }

        if (type is TransactionType.StockIn or TransactionType.StockOut)
        {
            return await PostStockAsync(request, scope, cancellationToken);
        }

        if (type is TransactionType.Split or TransactionType.Bonus or TransactionType.Scrip)
        {
            return await PostSplitAsync(request, scope, cancellationToken);
        }

        if (enteredTaxes.Count > 0)
        {
            return Domain.Entities.Transaction.PostEnteredInterest(
                scope.Tenant.Id,
                scope.Account.Id,
                currency,
                request.Amount!.Value,
                enteredTaxes,
                scope.BookedAt,
                request.Memo,
                request.Reference,
                TransactionSource.Manual);
        }

        return Domain.Entities.Transaction.Post(
            scope.Tenant.Id,
            scope.Account.Id,
            type,
            request.Amount!.Value,
            currency,
            scope.BookedAt,
            request.Memo,
            request.Reference,
            TransactionSource.Manual,
            currentSum,
            existingCount);
    }

    /// <summary>
    /// External caller numbers R5–R10: an External <c>Buy</c> / <c>Sell</c> uses the caller's executed price, fee and
    /// FX rate. No stored price, rate or trade fee schedule is read.
    /// </summary>
    private async Task<Domain.Entities.Transaction> PostTradeAsync(
        CreateTransactionCommand request,
        HandEntryScope scope,
        string accountCurrency,
        decimal currentCashSum,
        CancellationToken cancellationToken)
    {
        var item = request.Security!.Single();
        var instrument = await scope.ActiveInstrumentAsync(
            item.InstrumentId, nameof(CreateTransactionCommand.Security), cancellationToken);
        var quote = instrument.QuoteCurrency.Trim().ToUpperInvariant();
        var quoteDecimalPlaces = catalog.TryGet(quote)?.DecimalPlaces ?? 2;
        var held = await scope.HeldAsync(instrument.Id, item.Quantity, cancellationToken);

        var bookingCurrency = Money.Create(0m, accountCurrency).Currency;
        var crossCurrency = !string.Equals(quote, bookingCurrency, StringComparison.Ordinal);
        var failures = new List<ValidationFailure>();
        if (item.Price is null)
        {
            failures.Add(new ValidationFailure(
                PriceKey, "Price is required on an External account. Enter the executed price."));
        }

        if (request.Fee is { } fee && !FxConversionPricing.FitsDecimalPlaces(fee, quoteDecimalPlaces))
        {
            failures.Add(new ValidationFailure(
                nameof(CreateTransactionCommand.Fee), $"Fee can have at most {quoteDecimalPlaces} decimal places."));
        }

        if (crossCurrency && request.FxRate is null)
        {
            failures.Add(new ValidationFailure(
                nameof(CreateTransactionCommand.FxRate),
                "FxRate is required when the instrument currency differs from the account currency."));
        }
        else if (!crossCurrency && request.FxRate is not null)
        {
            failures.Add(new ValidationFailure(
                nameof(CreateTransactionCommand.FxRate),
                "FxRate cannot be set when the instrument currency is the account currency."));
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var price = Money.Create(item.Price!.Value, quote);
        var fxRate = request.FxRate ?? 1m;
        var appliedRate = crossCurrency
            ? AppliedFxRate.Create(
                quote, bookingCurrency, fxRate, FxConversionPricing.DateOf(scope.BookedAt), AppliedFxRate.CallerSource)
            : null;
        return scope.Type == TransactionType.Buy
            ? Domain.Entities.Transaction.PostBuy(
                scope.Tenant.Id,
                scope.Account.Id,
                scope.Account.Type,
                bookingCurrency,
                instrument.Id,
                item.Quantity,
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
            : Domain.Entities.Transaction.PostSell(
                scope.Tenant.Id,
                scope.Account.Id,
                scope.Account.Type,
                bookingCurrency,
                instrument.Id,
                item.Quantity,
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

    private static async Task<Domain.Entities.Transaction> PostStockAsync(
        CreateTransactionCommand request,
        HandEntryScope scope,
        CancellationToken cancellationToken)
    {
        var item = request.Security!.Single();
        var instrument = await scope.ActiveInstrumentAsync(
            item.InstrumentId, nameof(CreateTransactionCommand.Security), cancellationToken);
        var quote = instrument.QuoteCurrency.Trim();
        var held = await scope.HeldAsync(instrument.Id, item.Quantity, cancellationToken);
        if (scope.Type == TransactionType.StockIn)
        {
            return Domain.Entities.Transaction.PostStockIn(
                scope.Tenant.Id,
                scope.Account.Id,
                scope.Account.Type,
                instrument.Id,
                item.Quantity,
                item.Cost!.Value,
                quote,
                scope.BookedAt,
                request.Memo,
                request.Reference,
                TransactionSource.Manual);
        }

        return Domain.Entities.Transaction.PostStockOut(
            scope.Tenant.Id,
            scope.Account.Id,
            scope.Account.Type,
            instrument.Id,
            item.Quantity,
            quote,
            scope.BookedAt,
            request.Memo,
            request.Reference,
            TransactionSource.Manual,
            held.Quantity,
            held.Cost);
    }

    private static async Task<Domain.Entities.Transaction> PostSplitAsync(
        CreateTransactionCommand request,
        HandEntryScope scope,
        CancellationToken cancellationToken)
    {
        var item = request.Security!.Single();
        var instrument = await scope.ActiveInstrumentAsync(
            item.InstrumentId, nameof(CreateTransactionCommand.Security), cancellationToken);
        // Backdated entries R14: the new total is the quantity of the holding from the entry's bookedAt.
        var held = await scope.HeldAsync(instrument.Id, item.Quantity, cancellationToken);
        return Domain.Entities.Transaction.PostSplit(
            scope.Tenant.Id,
            scope.Account.Id,
            scope.Account.Type,
            scope.Type,
            instrument.Id,
            item.Quantity,
            instrument.QuoteCurrency,
            scope.BookedAt,
            request.Memo,
            request.Reference,
            TransactionSource.Manual,
            held.Quantity,
            held.Cost);
    }
}
