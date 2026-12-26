using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Orders.Commands;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R26: a TenantAdmin has a payment paid that waits for the fund's cash or that failed.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public sealed class PayFundChargePaymentCommand : IRequest
{
    /// <summary>The fund and the payment from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    [JsonIgnore]
    public Guid PaymentId { get; set; }

    public string? RowVersion { get; init; }

    /// <summary>Refused when present (R1).</summary>
    public JsonElement? TenantId { get; init; }
}

public class PayFundChargePaymentCommandValidator : AbstractValidator<PayFundChargePaymentCommand>
{
    public PayFundChargePaymentCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.TenantId).Must(OrderBodyRules.IsAbsent).WithMessage("TenantId cannot be set.");
    }
}

public class PayFundChargePaymentCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies)
    : IRequestHandler<PayFundChargePaymentCommand>
{
    public Task Handle(PayFundChargePaymentCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var payment = await db.FundChargePayments
                              .SingleOrDefaultAsync(row => row.ManagedFundId == fund.Id && row.PublicId == request.PaymentId, token)
                          ?? throw new NotFoundException("Fund charge payment", request.PaymentId);
            FundChargeWrites.EnsureCurrent(payment.RowVersion, request.RowVersion);
            try
            {
                payment.EnsureCanBePaid();
            }
            catch (FundChargePaymentStatusException exception)
            {
                throw StatusError(exception.Message);
            }

            var currency = fund.BaseCurrency.Trim();
            var money = await FundChargePayments.MoneyAsync(db, fund, token);
            if (!money.HasOpenAccount)
            {
                throw StatusError($"The fund has no open account in {currency}.");
            }

            if (money.FundBank is null)
            {
                throw StatusError($"The fund has no active bank account in {currency}.");
            }

            if (money.FirmBank is null)
            {
                throw StatusError($"The firm has no active bank account in {currency}.");
            }

            if (money.Payable < payment.Amount)
            {
                var places = FundExpenseRules.Decimals(currencies, fund);
                string Text(decimal value) => $"{value.ToString($"N{places}", CultureInfo.InvariantCulture)} {currency}";
                throw StatusError($"The fund account can pay {Text(Math.Max(0m, money.Payable))} and this payment is {Text(payment.Amount)}.");
            }

            payment.StartPayment(money.FundBank, money.FirmBank);

            // The person who asked is on the outgoing payment, by the audit of the request.
            FundChargePayments.AddOutgoing(db, payment, money.FundBank, createdBy: null);
        }, cancellationToken);

    private static Exception StatusError(string message) => ManagedFundRules.Error(nameof(FundChargePayment.Status), message);
}
