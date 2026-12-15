using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R11, R13: the provider screenings a submit or the repeat asks for.</summary>
public static class ScreeningRequests
{
    /// <summary>
    /// R11, R13: a <c>Pending</c> provider screening with <paramref name="trigger"/> for each party of the kind Person of
    /// <paramref name="submission"/> on <paramref name="connection"/>, but none for a party that a screening covers or
    /// that has one waiting of the same name and date of birth, and none for a party with nothing to screen. The
    /// screenings are added to <paramref name="db"/>; the caller saves them.
    /// </summary>
    public static async Task<IReadOnlyList<DueDiligenceScreening>> AddAsync(
        IApplicationDbContext db,
        DueDiligenceRecord record,
        DueDiligenceSubmission submission,
        string connection,
        ScreeningTrigger trigger,
        DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        var screenings = await db.DueDiligenceScreenings.IgnoreQueryFilters().AsNoTracking()
            .Where(screening => screening.RecordId == record.Id)
            .ToListAsync(cancellationToken);
        var added = new List<DueDiligenceScreening>();
        // Due-diligence-entities R32: each person under due diligence in the submission, and no other.
        foreach (var party in record.PartiesIn(submission)
                     .Where(party => party.Kind == PartyKind.Person && submission.IsUnderDueDiligence(party)))
        {
            var particulars = submission.ParticularsOf(party);
            if (ScreenedParticulars.Of(particulars) is null
                || screenings.Any(screening => screening.PartyId == party.Id
                                               && (screening.Covers(particulars) || screening.WaitsFor(particulars))))
            {
                continue;
            }

            var screening = DueDiligenceScreening.Request(
                record.TenantId, record.Id, party.Id, submission.Id, particulars, trigger, connection, null, at);
            db.DueDiligenceScreenings.Add(screening);
            added.Add(screening);
        }

        return added;
    }
}
