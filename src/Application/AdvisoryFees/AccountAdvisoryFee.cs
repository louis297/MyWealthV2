using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdvisoryFees;

/// <summary>Advisory-fee-accrual R13–R17, R19: one account through a date.</summary>
public class AccountAdvisoryFee : IAccountAdvisoryFee
{
    public Task<AccruedDays> AccrueThroughAsync(
        Account account, DateOnly throughDate, AdvisoryFeeRun run, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
