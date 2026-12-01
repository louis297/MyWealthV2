using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R23: a SystemAdmin runs the advisory fee of a Tenant through a date; it runs at once.</summary>
[Authorize(Policy = Policies.AdvisoryFeeRunsStart)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class StartAdvisoryFeeRunCommand : IRequest<Guid>
{
    public Guid? TenantId { get; init; }

    public string? ThroughDate { get; init; }
}

/// <summary>R23: <c>tenantId</c> is required; <c>throughDate</c> is a <c>yyyy-MM-dd</c> date not after the last final
/// day. There is no option that allows a later date.</summary>
public class StartAdvisoryFeeRunCommandValidator : AbstractValidator<StartAdvisoryFeeRunCommand>
{
    public StartAdvisoryFeeRunCommandValidator(TimeProvider time)
    {
        RuleFor(command => command.TenantId).NotEmpty().WithMessage("TenantId is required.");
        RuleFor(command => command.ThroughDate)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("ThroughDate is required.")
            .Must(MarketDataDates.IsEmptyOrDate).WithMessage($"ThroughDate {MarketDataDates.FormatMessage}")
            .Must(date => MarketDataDates.Parse(date) <= ValuationRules.LastFinalDay(LedgerDay.Of(time.GetUtcNow())))
            .WithMessage(StartAdvisoryFeeRunCommandHandler.NotFinalMessage);
    }
}

public class StartAdvisoryFeeRunCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, IRunAdvisoryFees runAdvisoryFees)
    : IRequestHandler<StartAdvisoryFeeRunCommand, Guid>
{
    public const string NotFinalMessage = "An advisory fee can be accrued only for a day whose valuation can be stored.";

    public async Task<Guid> Handle(StartAdvisoryFeeRunCommand request, CancellationToken cancellationToken)
    {
        // R23: an unknown tenant is 404; a disabled one is run.
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
                         .SingleOrDefaultAsync(row => row.PublicId == request.TenantId, cancellationToken)
                     ?? throw new NotFoundException("Tenant", request.TenantId!);
        var throughDate = MarketDataDates.Parse(request.ThroughDate)!.Value;
        var run = await runAdvisoryFees.RunAsync(
            tenant.Id, throughDate, AdvisoryFeeRunTrigger.Manual, currentUser.Person?.Id, cancellationToken);
        return run.PublicId;
    }
}
