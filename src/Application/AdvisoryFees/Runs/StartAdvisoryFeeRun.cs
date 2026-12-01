using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R23: a SystemAdmin runs the advisory fee of a Tenant through a date; it runs at once.</summary>
[Authorize(Policy = Policies.AdvisoryFeeRunsStart)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class StartAdvisoryFeeRunCommand : IRequest<Guid>
{
    public Guid? TenantId { get; init; }

    public string? ThroughDate { get; init; }
}

public class StartAdvisoryFeeRunCommandHandler : IRequestHandler<StartAdvisoryFeeRunCommand, Guid>
{
    public const string NotFinalMessage = "An advisory fee can be accrued only for a day whose valuation can be stored.";

    public Task<Guid> Handle(StartAdvisoryFeeRunCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
