using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.TradeSchedules;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Commands;

/// <summary>Create an advisory fee schedule row (advisory-fee-accrual R2, R3, R6).</summary>
[Authorize(Policy = Policies.FeesManage)]
public class CreateAdvisoryFeeScheduleCommand : IRequest<Guid>
{
    public Guid? TenantId { get; init; }

    public string? Currency { get; init; }

    public DateOnly? EffectiveFrom { get; init; }

    public List<FeeBandInput>? Bands { get; init; }
}

public class CreateAdvisoryFeeScheduleCommandHandler : IRequestHandler<CreateAdvisoryFeeScheduleCommand, Guid>
{
    public Task<Guid> Handle(CreateAdvisoryFeeScheduleCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
