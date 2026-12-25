using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.LedgerReplays;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.ValueObjects;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions.Commands.CreateOpeningHoldings;

/// <summary>
/// Transaction-create-routes R20: the holdings an External account opens with (<c>POST /transactions/opening-holdings</c>),
/// one leg per Instrument at the caller's cost, with no cash. The one route with a list. A member the body or a leg does
/// not have is refused (R3).
/// </summary>
[Authorize(Policy = Policies.TransactionsCreate)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateOpeningHoldingsCommand : HandEntryCommand
{
    public List<OpeningHoldingLeg>? Security { get; init; }

    protected override TransactionType? FixedType => TransactionType.OpeningHoldings;

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed class OpeningHoldingLeg
    {
        public Guid InstrumentId { get; init; }

        public decimal Quantity { get; init; }

        /// <summary>The total cost of the quantity, in the Instrument's quote currency.</summary>
        public decimal? Cost { get; init; }
    }
}

public class CreateOpeningHoldingsCommandValidator : AbstractValidator<CreateOpeningHoldingsCommand>
{
    public CreateOpeningHoldingsCommandValidator(ICurrentUser currentUser, TimeProvider time)
    {
        HandEntryRules.AddCommon(this, currentUser, time);
        RuleFor(command => command.Security)
            .NotEmpty()
            .WithMessage("Security must contain at least one leg.");
        RuleForEach(command => command.Security).ChildRules(leg =>
        {
            leg.RuleFor(item => item.InstrumentId).NotEmpty();
            leg.RuleFor(item => item.Quantity).GreaterThan(0);
            leg.RuleFor(item => item.Cost).NotNull().GreaterThanOrEqualTo(0);
        });
    }
}

public class CreateOpeningHoldingsCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    TimeProvider time,
    ILedgerReplays ledgerReplays)
    : IRequestHandler<CreateOpeningHoldingsCommand, IdempotentResult>
{
    public Task<IdempotentResult> Handle(CreateOpeningHoldingsCommand request, CancellationToken cancellationToken) =>
        new HandEntry(db, currentUser, catalog, time, ledgerReplays).PostAsync(
            HandEntryRules.RequestOf(request),
            new
            {
                accountId = request.AccountId,
                security = request.Security?.Select(leg => new
                {
                    instrumentId = leg.InstrumentId,
                    quantity = leg.Quantity,
                    cost = leg.Cost
                }),
                bookedAt = request.BookedAt?.ToString("o"),
                memo = request.Memo,
                reference = request.Reference,
                tenantId = request.TenantId
            },
            async (scope, token) =>
            {
                var legs = new List<OpeningSecurityLeg>();
                foreach (var (index, item) in request.Security!.Index())
                {
                    // Holdings R11: a disabled Instrument is refused at Security.
                    var instrument = await scope.ActiveInstrumentAsync(
                        item.InstrumentId,
                        nameof(CreateOpeningHoldingsCommand.Security),
                        $"{nameof(CreateOpeningHoldingsCommand.Security)}[{index}].{nameof(item.InstrumentId)}",
                        token);
                    legs.Add(OpeningSecurityLeg.Create(
                        instrument.Id, item.Quantity, item.Cost!.Value, instrument.QuoteCurrency.Trim()));
                }

                var instrumentIds = legs.Select(leg => leg.InstrumentId).ToList();
                var alreadyOpened = await (
                    from securityLeg in db.TransactionSecurityLegs
                    where securityLeg.AccountId == scope.Account.Id && instrumentIds.Contains(securityLeg.InstrumentId)
                    select securityLeg.Id).AnyAsync(token);
                if (alreadyOpened)
                {
                    throw new ValidationException([
                        new ValidationFailure(
                            nameof(CreateOpeningHoldingsCommand.Security),
                            "OpeningHoldings must be the first security activity for that instrument.")
                    ]);
                }

                return Transaction.PostOpeningHoldings(
                    scope.Tenant.Id,
                    scope.Account.Id,
                    scope.Account.Type,
                    scope.BookedAt,
                    request.Memo,
                    request.Reference,
                    TransactionSource.Manual,
                    legs);
            },
            cancellationToken);
}
