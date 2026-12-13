using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R26 to R28: the one door. A Custodial account is opened or reopened only for a Customer whose
/// record is approved; no other flow reads the status of a record.
/// </summary>
public static class DueDiligenceGate
{
    public static async Task EnsureApprovedAsync(IApplicationDbContext db, int customerId, CancellationToken cancellationToken)
    {
        var approved = await db.DueDiligenceRecords.AsNoTracking()
            .AnyAsync(record => record.CustomerId == customerId && record.Status == DueDiligenceSubmissionStatus.Approved,
                cancellationToken);
        if (!approved)
        {
            throw new DueDiligenceNotApprovedException();
        }
    }
}
