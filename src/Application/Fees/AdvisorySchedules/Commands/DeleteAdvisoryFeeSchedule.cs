using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Commands;

/// <summary>Delete a pending advisory fee schedule row (advisory-fee-accrual R6).</summary>
[Authorize(Policy = Policies.FeesManage)]
public record DeleteAdvisoryFeeScheduleCommand(Guid Id) : IRequest;

public class DeleteAdvisoryFeeScheduleCommandHandler : IRequestHandler<DeleteAdvisoryFeeScheduleCommand>
{
    public Task Handle(DeleteAdvisoryFeeScheduleCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
