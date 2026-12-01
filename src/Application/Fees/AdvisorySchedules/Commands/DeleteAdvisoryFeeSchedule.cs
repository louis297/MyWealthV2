using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Commands;

/// <summary>Delete a pending advisory fee schedule row (advisory-fee-accrual R6).</summary>
[Authorize(Policy = Policies.FeesManage)]
public record DeleteAdvisoryFeeScheduleCommand(Guid Id) : IRequest;

public class DeleteAdvisoryFeeScheduleCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider time)
    : IRequestHandler<DeleteAdvisoryFeeScheduleCommand>
{
    public async Task Handle(DeleteAdvisoryFeeScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await AdvisoryFeeScheduleRules.LoadAsync(db, currentUser, request.Id, tracking: true, cancellationToken);
        try
        {
            schedule.EnsureDeletable(AdvisoryFeeScheduleRules.Today(time));
        }
        catch (AdvisoryFeeScheduleInEffectException)
        {
            throw new AdvisoryFeeScheduleInEffectProblem();
        }

        db.AdvisoryFeeBands.RemoveRange(schedule.BandRows);
        db.AdvisoryFeeSchedules.Remove(schedule);
        await db.SaveChangesAsync(cancellationToken);
    }
}
