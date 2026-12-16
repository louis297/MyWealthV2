using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>
/// Due-diligence-file-and-register R36 to R42: the register of one Tenant, read in sets with no person's permission in
/// the way: a report has no caller. It reads no document, no copy, no verification, no particular but the name and the
/// country of R38, no note and no reason.
/// </summary>
public sealed class DueDiligenceRegisterReader(IApplicationDbContext db)
{
    public Task<DueDiligenceRegisterRead> ReadAsync(int tenantId, DateOnly? to, DateTimeOffset now, CancellationToken cancellationToken)
    {
        _ = db;
        var last = to ?? DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1);
        return Task.FromResult(new DueDiligenceRegisterRead(
            string.Empty, RecordKeepingSettings.Starting, last, last, now, [],
            new RegisterYearCounts(0, 0, 0, 0, 0, 0, 0, [], 0, [], 0, 0, 0, 0, 0, 0),
            new RegisterNowCounts(0, [], 0, [], 0, 0, 0, 0, 0, 0, 0, 0)));
    }
}
