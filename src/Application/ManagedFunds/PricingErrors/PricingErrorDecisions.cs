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
        RuleFor(body => body.RowVersion).NotEmpty();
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
    private static readonly string[] Outcomes = Enum.GetNames<PricingErrorOutcome>();

    public ProposePricingErrorCommandValidator()
    {
        RuleFor(command => command.Outcome)
            .Must(outcome => Outcomes.Contains(outcome, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Outcome must be {string.Join(" or ", Outcomes)}.");
        RuleFor(command => command.Reason)
            .Must(reason => reason?.Trim().Length is >= 1 and <= PricingError.OutcomeReasonMaxLength)
            .WithMessage($"Reason must be 1 to {PricingError.OutcomeReasonMaxLength} characters.");
    }
}

public class ProposePricingErrorCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ProposePricingErrorCommand>
{
    public Task Handle(ProposePricingErrorCommand request, CancellationToken cancellationToken) =>
        PricingErrorWrites.StepAsync(
            db, currentUser, request,
            error => error.Propose(
                Enum.Parse<PricingErrorOutcome>(request.Outcome!, ignoreCase: true), request.Reason!, FundChargeWrites.PersonId(currentUser),
                time.GetUtcNow()),
            cancellationToken);
}

/// <summary>Fund-pricing-errors R21: drops the proposal; the error is a draft again.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WithdrawPricingErrorCommand : PricingErrorStepBody, IRequest;

public class WithdrawPricingErrorCommandValidator : PricingErrorStepBodyValidator<WithdrawPricingErrorCommand>;

public class WithdrawPricingErrorCommandHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<WithdrawPricingErrorCommand>
{
    public Task Handle(WithdrawPricingErrorCommand request, CancellationToken cancellationToken) =>
        PricingErrorWrites.StepAsync(db, currentUser, request, error => error.Withdraw(), cancellationToken);
}

/// <summary>Fund-pricing-errors R22, R23: a second TenantAdmin approves what was proposed. The next valuation run applies a material
/// error; the approval posts nothing.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ApprovePricingErrorCommand : PricingErrorStepBody, IRequest;

public class ApprovePricingErrorCommandValidator : PricingErrorStepBodyValidator<ApprovePricingErrorCommand>;

public class ApprovePricingErrorCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ApprovePricingErrorCommand>
{
    public Task Handle(ApprovePricingErrorCommand request, CancellationToken cancellationToken) =>
        PricingErrorWrites.StepAsync(
            db, currentUser, request, error => error.Approve(FundChargeWrites.PersonId(currentUser), time.GetUtcNow()), cancellationToken);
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
    public WritePricingErrorFollowUpCommandValidator() =>
        RuleFor(command => command.PreventionSteps)
            .Must(steps => steps is null || steps.Trim().Length is >= 1 and <= PricingError.PreventionStepsMaxLength)
            .WithMessage($"PreventionSteps must be 1 to {PricingError.PreventionStepsMaxLength} characters.");
}

public class WritePricingErrorFollowUpCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WritePricingErrorFollowUpCommand>
{
    public Task Handle(WritePricingErrorFollowUpCommand request, CancellationToken cancellationToken) =>
        PricingErrorWrites.StepAsync(
            db, currentUser, request,
            error => error.WriteFollowUp(request.CorrectedOn, request.PreventionSteps, FundExpenseRules.Day(time.GetUtcNow())),
            cancellationToken, requireOpen: false);
}
