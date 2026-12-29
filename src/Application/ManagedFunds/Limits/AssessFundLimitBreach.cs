using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>Fund-limits R18: what the firm says of a limit breach, kept beside every earlier assessment.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class AssessFundLimitBreachCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The breach from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid BreachId { get; set; }

    public string? Outcome { get; init; }

    public DateOnly? AwareOn { get; init; }

    public string? Cause { get; init; }

    public string? Reason { get; init; }

    public string? CorrectionSteps { get; init; }

    public string? PreventionSteps { get; init; }

    public string? Timeframe { get; init; }

    public DateOnly? ReportedOn { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

/// <summary>The shape of the texts, and that a day and an outcome are there. What they say of the breach, the Domain checks.</summary>
public class AssessFundLimitBreachCommandValidator : AbstractValidator<AssessFundLimitBreachCommand>
{
    public AssessFundLimitBreachCommandValidator()
    {
        RuleFor(command => command.Outcome)
            .Must(outcome => FundLimitBreachRules.Named<LimitBreachOutcome>(outcome) is not null)
            .WithMessage("Outcome must be Material, NotMaterial, RequirementNotMet or ExceptionApplies.");
        RuleFor(command => command.AwareOn).NotNull().WithMessage(LimitBreachStatement.AwareOnMessage);
        RuleFor(command => command.Cause).MustBeAText(nameof(AssessFundLimitBreachCommand.Cause), FundLimitBreachAssessment.TextMaxLength);
        RuleFor(command => command.Reason).MustBeAText(nameof(AssessFundLimitBreachCommand.Reason), FundLimitBreachAssessment.TextMaxLength);
        RuleFor(command => command.CorrectionSteps)
            .MustBeAText(nameof(AssessFundLimitBreachCommand.CorrectionSteps), FundLimitBreachAssessment.TextMaxLength)
            .When(command => command.CorrectionSteps is not null);
        RuleFor(command => command.PreventionSteps)
            .MustBeAText(nameof(AssessFundLimitBreachCommand.PreventionSteps), FundLimitBreachAssessment.TextMaxLength)
            .When(command => command.PreventionSteps is not null);
        RuleFor(command => command.Timeframe)
            .MustBeAText(nameof(AssessFundLimitBreachCommand.Timeframe), FundLimitBreachAssessment.TimeframeMaxLength)
            .When(command => command.Timeframe is not null);
        this.RefuseTenant(command => command.TenantId);
    }
}

public class AssessFundLimitBreachCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<AssessFundLimitBreachCommand, Guid>
{
    public async Task<Guid> Handle(AssessFundLimitBreachCommand request, CancellationToken cancellationToken)
    {
        var (by, id) = (FundUpdateReleaseRules.PersonOf(currentUser), Guid.Empty);
        await FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var breach = await FundLimitBreachRules.FindAsync(db, fund, request.BreachId, token);
            FundLimitBreachRules.Refuse(breach.Status == LimitBreachStatus.Withdrawn ? FundLimitBreach.WithdrawnMessage : null);
            var today = UnitPricingSettingsRules.Today(time);
            var statement = new LimitBreachStatement(
                FundLimitBreachRules.Named<LimitBreachOutcome>(request.Outcome)!.Value, request.AwareOn!.Value, request.Cause!, request.Reason!,
                request.CorrectionSteps, request.PreventionSteps, request.Timeframe, request.ReportedOn);
            if (statement.RefusalFor(breach, today) is var (field, message))
            {
                throw ManagedFundRules.Error(field, message);
            }

            id = breach.Assess(statement, by.Id, by.Name, today, time.GetUtcNow()).PublicId;
        }, cancellationToken, requireOpen: false);
        return id;
    }
}
