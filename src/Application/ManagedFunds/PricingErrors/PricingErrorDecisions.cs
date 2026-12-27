using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>What every write on a pricing error that exists carries.</summary>
public abstract class PricingErrorStepBody
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The pricing error from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid ErrorId { get; set; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public abstract class PricingErrorStepBodyValidator<TBody> : AbstractValidator<TBody>
    where TBody : PricingErrorStepBody
{
    protected PricingErrorStepBodyValidator()
    {
        this.RefuseTenant(body => body.TenantId);
    }
}

/// <summary>Fund-pricing-errors R21: a person says whether the error is material.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ProposePricingErrorCommand : PricingErrorStepBody, IRequest
{
    public string? Outcome { get; init; }

    public string? Reason { get; init; }
}

public class ProposePricingErrorCommandValidator : PricingErrorStepBodyValidator<ProposePricingErrorCommand>
{
    public ProposePricingErrorCommandValidator()
    {
    }
}

public class ProposePricingErrorCommandHandler
    : IRequestHandler<ProposePricingErrorCommand>
{
    public Task Handle(ProposePricingErrorCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-pricing-errors R21: drops the proposal; the error is a draft again.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WithdrawPricingErrorCommand : PricingErrorStepBody, IRequest;

public class WithdrawPricingErrorCommandValidator : PricingErrorStepBodyValidator<WithdrawPricingErrorCommand>;

public class WithdrawPricingErrorCommandHandler : IRequestHandler<WithdrawPricingErrorCommand>
{
    public Task Handle(WithdrawPricingErrorCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-pricing-errors R22, R23: a second TenantAdmin approves what was proposed. The next valuation run applies a material
/// error; the approval posts nothing.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ApprovePricingErrorCommand : PricingErrorStepBody, IRequest;

public class ApprovePricingErrorCommandValidator : PricingErrorStepBodyValidator<ApprovePricingErrorCommand>;

public class ApprovePricingErrorCommandHandler
    : IRequestHandler<ApprovePricingErrorCommand>
{
    public Task Handle(ApprovePricingErrorCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-pricing-errors R24: when the cause was put right and what prevents another, in any status.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WritePricingErrorFollowUpCommand : PricingErrorStepBody, IRequest
{
    public DateOnly? CorrectedOn { get; init; }

    public string? PreventionSteps { get; init; }
}

public class WritePricingErrorFollowUpCommandValidator : PricingErrorStepBodyValidator<WritePricingErrorFollowUpCommand>
{
    public WritePricingErrorFollowUpCommandValidator()
    {
    }
}

public class WritePricingErrorFollowUpCommandHandler
    : IRequestHandler<WritePricingErrorFollowUpCommand>
{
    public Task Handle(WritePricingErrorFollowUpCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
