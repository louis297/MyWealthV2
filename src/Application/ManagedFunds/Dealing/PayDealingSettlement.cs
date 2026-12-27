using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Orders.Commands;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R25: a TenantAdmin has a settlement paid that waits for cash or whose payment failed.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public sealed class PayDealingSettlementCommand : IRequest
{
    /// <summary>The fund and the settlement from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    [JsonIgnore]
    public Guid SettlementId { get; set; }

    public string? RowVersion { get; init; }

    /// <summary>Refused when present (R1).</summary>
    public JsonElement? TenantId { get; init; }
}

public class PayDealingSettlementCommandValidator : AbstractValidator<PayDealingSettlementCommand>
{
    public PayDealingSettlementCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.TenantId).Must(OrderBodyRules.IsAbsent).WithMessage("TenantId cannot be set.");
    }
}

public class PayDealingSettlementCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies)
    : IRequestHandler<PayDealingSettlementCommand>
{
    public async Task Handle(PayDealingSettlementCommand request, CancellationToken cancellationToken)
    {
        var fund = await ManagedFundRules.FindOwnAsync(db, currentUser, request.FundId, cancellationToken);
        try
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                db.ClearTrackedChanges();
                await PayAsync(request, fund, token);
                await db.SaveChangesAsync(token);
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }

    private async Task PayAsync(PayDealingSettlementCommand request, Domain.Entities.ManagedFund fund, CancellationToken cancellationToken)
    {
        var settlement = await db.DealingSettlements
                             .SingleOrDefaultAsync(
                                 row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == request.SettlementId,
                                 cancellationToken)
                         ?? throw new NotFoundException("Dealing settlement", request.SettlementId);
        if (!string.Equals(Convert.ToBase64String(settlement.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        try
        {
            settlement.EnsureCanBePaid();
        }
        catch (DealingSettlementStatusException exception)
        {
            throw StatusError(exception.Message);
        }

        var currency = fund.BaseCurrency.Trim();
        var (clientMoney, fundBank) = await DealingSettlementPayments.BankAccountsAsync(db, fund, cancellationToken);
        if (fundBank is null)
        {
            throw StatusError($"The fund has no active bank account in {currency}.");
        }

        if (clientMoney is null)
        {
            throw StatusError($"The firm has no active client money account in {currency}.");
        }

        if (settlement.Direction != DealingDirection.Applications)
        {
            var payable = await DealingSettlementPayments.PayableAsync(db, fund, cancellationToken);
            if (payable < settlement.Amount)
            {
                var places = currencies.TryGet(currency)?.DecimalPlaces ?? 2;
                string Money(decimal value) => $"{value.ToString($"N{places}", CultureInfo.InvariantCulture)} {currency}";
                throw StatusError($"The fund account can pay {Money(Math.Max(0m, payable))} and this settlement is {Money(settlement.Amount)}.");
            }
        }

        settlement.StartPayment(clientMoney, fundBank);

        // The person who asked is on the payment, by the audit of the request.
        DealingSettlementPayments.AddPayment(db, settlement, clientMoney, fundBank, createdBy: null);
    }

    private static Exception StatusError(string message) => ManagedFundRules.Error(nameof(DealingSettlement.Status), message);
}
