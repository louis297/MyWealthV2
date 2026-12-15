using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R22: what a run of the repeat did: the screenings it wrote and the Tenants it could not finish.</summary>
public sealed record ScreeningRepeatOutcome(int Written, int FailedTenants);

/// <summary>
/// Due-diligence-screening R13, R14, R22: the job <c>screening-repeat</c>. It reads local tables only and calls no
/// provider: for each Tenant that repeats, one after another, it writes the <c>Pending</c> screenings that are due, each
/// record in a transaction of its own; the job of R17 sends them. A party of an approved submission is due when no
/// provider screening of its name and date of birth was asked for in the last <c>repeatDays</c> days.
/// </summary>
public class RequestRepeatScreenings(
    IApplicationDbContext db,
    IScreeningConnections connections,
    TimeProvider time,
    ILogger<RequestRepeatScreenings> logger)
{
    public async Task<ScreeningRepeatOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        // R13: a Tenant that repeats, names a connection this host has, and is not disabled.
        var tenants = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => tenant.IsActive && tenant.ScreeningRepeatDays != null && tenant.ScreeningConnection != null)
            .OrderBy(tenant => tenant.Id)
            .Select(tenant => new { tenant.Id, tenant.PublicId, Connection = tenant.ScreeningConnection!, Days = tenant.ScreeningRepeatDays!.Value })
            .ToListAsync(cancellationToken);
        int written = 0, failed = 0;
        foreach (var tenant in tenants.Where(tenant => connections.IsConfigured(tenant.Connection)))
        {
            try
            {
                written += await RunTenantAsync(tenant.Id, tenant.Connection, tenant.Days, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
                logger.LogError(exception, "The screening repeat of tenant {TenantId} failed; the run goes on.", tenant.PublicId);
            }
        }

        return new ScreeningRepeatOutcome(written, failed);
    }

    private async Task<int> RunTenantAsync(int tenantId, string connection, int days, CancellationToken cancellationToken)
    {
        // R13: an approved record of a Customer who is not Disabled.
        var recordIds = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(record => record.TenantId == tenantId && record.Status == DueDiligenceSubmissionStatus.Approved)
            .Join(db.Users.IgnoreQueryFilters(), record => record.CustomerId, user => user.Id, (record, user) => new { record.Id, user.Status })
            .Where(row => row.Status != UserStatus.Disabled)
            .OrderBy(row => row.Id)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        var written = 0;
        foreach (var recordId in recordIds)
        {
            written += await RunRecordAsync(recordId, connection, days, cancellationToken);
            db.ClearTrackedChanges();
        }

        return written;
    }

    private async Task<int> RunRecordAsync(int recordId, string connection, int days, CancellationToken cancellationToken)
    {
        var record = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Parties)
            .Include(row => row.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(row => row.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .SingleAsync(row => row.Id == recordId, cancellationToken);
        if (record.ApprovedSubmission is not { } approved)
        {
            return 0;
        }

        var now = time.GetUtcNow();
        var since = now.AddDays(-days);
        var screenings = await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking()
            .Where(screening => screening.RecordId == recordId && screening.Kind == ScreeningKind.Provider)
            .ToListAsync(cancellationToken);
        var written = 0;
        // Due-diligence-entities R32: each person under due diligence in the approved submission.
        foreach (var party in record.PartiesIn(approved)
                     .Where(party => party.Kind == PartyKind.Person && approved.IsUnderDueDiligence(party)))
        {
            // R14: the repeat screens the approved particulars: the Customer the firm took on.
            var particulars = approved.ParticularsOf(party);
            if (ScreenedParticulars.Of(particulars) is not { } screened
                || screenings.Any(screening => screening.PartyId == party.Id
                                               && screening.Particulars == screened
                                               && (screening.RequestedAt > since || screening.Status == ScreeningStatus.Pending)))
            {
                continue;
            }

            var screening = DueDiligenceScreening.Request(
                record.TenantId, record.Id, party.Id, approved.Id, particulars, ScreeningTrigger.Repeat, connection, null, now);
            screening.CreatedBy = SystemActor.Name;
            db.DueDiligenceScreenings.Add(screening);
            written++;
        }

        if (written > 0)
        {
            await db.ExecuteInTransactionAsync(token => db.SaveChangesAsync(token), cancellationToken);
        }

        return written;
    }
}
