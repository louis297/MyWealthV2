using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R18, R20, R21: one advisory fee run of one Tenant through a date. Used by the daily job
/// and the manual run.</summary>
public interface IRunAdvisoryFees
{
    Task<AdvisoryFeeRun> RunAsync(
        int tenantId,
        DateOnly throughDate,
        AdvisoryFeeRunTrigger trigger,
        int? ranByUserId,
        CancellationToken cancellationToken);
}
