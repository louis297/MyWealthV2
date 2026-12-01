using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R18, R20, R21: one run of one Tenant.</summary>
public class RunAdvisoryFees : IRunAdvisoryFees
{
    public Task<AdvisoryFeeRun> RunAsync(
        int tenantId,
        DateOnly throughDate,
        AdvisoryFeeRunTrigger trigger,
        int? ranByUserId,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
