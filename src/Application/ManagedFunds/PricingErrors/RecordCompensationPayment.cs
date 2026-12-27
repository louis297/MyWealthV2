using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R29: one person records that the firm paid a line by itself. The platform moves no money for it.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class RecordCompensationPaymentCommand : PricingErrorStepBody, IRequest
{
    /// <summary>The compensation line from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid LineId { get; set; }

    public DateOnly? PaidOn { get; init; }

    public string? Note { get; init; }
}

public class RecordCompensationPaymentCommandValidator : PricingErrorStepBodyValidator<RecordCompensationPaymentCommand>;

public class RecordCompensationPaymentCommandHandler : IRequestHandler<RecordCompensationPaymentCommand>
{
    public Task Handle(RecordCompensationPaymentCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
