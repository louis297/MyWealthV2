using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R41: the state of the screening of a record.</summary>
public enum ScreeningState
{
    /// <summary>No screening covers a party, and none waits.</summary>
    NotAsked,

    /// <summary>A party has no covering screening, and a party has one that waits.</summary>
    Waiting,

    /// <summary>A screening covers every party of the kind Person of the current submission.</summary>
    Answered
}

/// <summary>R16, R42: the screening of one party of the current submission.</summary>
/// <param name="Covering">The latest screening that covers the party, or null.</param>
/// <param name="Pending">Its oldest screening that waits for its answer, or null.</param>
/// <param name="Hits">Every hit of the party.</param>
public sealed record PartyScreening(
    DueDiligenceParty Party,
    PersonParticulars Current,
    DueDiligenceScreening? Covering,
    DueDiligenceScreening? Pending,
    IReadOnlyList<ScreeningHit> Hits)
{
    /// <summary>Due-diligence-entities R32: whether the party is under due diligence in the current submission, and so
    /// asked to be screened.</summary>
    public bool UnderDueDiligence { get; init; } = true;

    /// <summary>R16: a screening covers the party and no hit of it waits for a decision.</summary>
    public bool Screened => Covering is not null && HitsToDecide == 0;

    /// <summary>R33, R41: the hits that are <c>Open</c> or <c>NotAMatchProposed</c>.</summary>
    public int HitsToDecide => Hits.Count(hit => !hit.IsDecided);
}

/// <summary>R16, R33 to R35, R38, R41: the screening of the parties of the kind Person of a current submission.</summary>
public sealed record RecordScreening(IReadOnlyList<PartyScreening> Parties)
{
    /// <summary>Due-diligence-entities R32: the parties asked to be screened, the persons under due diligence.</summary>
    private IEnumerable<PartyScreening> Asked => Parties.Where(party => party.UnderDueDiligence);

    /// <summary>R16, due-diligence-entities R32, R33: every person under due diligence is screened, and no hit of a
    /// party in the submission waits for a decision. A record with no such person is not.</summary>
    public bool Screened => Asked.Any() && Asked.All(party => party.Covering is not null) && HitsToDecide == 0;

    /// <summary>R34: a screening covers every person under due diligence.</summary>
    public bool Covered => Asked.Any() && Asked.All(party => party.Covering is not null);

    public ScreeningState State =>
        Covered ? ScreeningState.Answered
        : Asked.Any(party => party.Pending is not null) ? ScreeningState.Waiting
        : ScreeningState.NotAsked;

    public int HitsToDecide => Parties.Sum(party => party.HitsToDecide);

    /// <summary>R41: the kinds with a hit that is <c>Match</c>, in their order.</summary>
    public IReadOnlyList<ScreeningHitKind> Matches =>
        Enum.GetValues<ScreeningHitKind>()
            .Where(kind => Parties.Any(party => party.Hits.Any(hit => hit.Kind == kind && hit.Status == ScreeningHitStatus.Match)))
            .ToList();

    /// <summary>R33: a hit that is not decided.</summary>
    public bool HasHitToDecide => HitsToDecide > 0;

    /// <summary>The empty screening of a Customer with no record.</summary>
    public static RecordScreening None { get; } = new([]);
}

/// <summary>
/// Due-diligence-screening R16: one reader, given the current submission, the screenings and the hits of its parties.
/// The staff read, the screening read and the two decision handlers call it. Nothing it works out is stored.
/// </summary>
public static class ScreeningReader
{
    /// <summary>R1, R41: whether the caller reads the screening, its hits and the two indicators of R38.</summary>
    public static bool ReadsScreening(ICurrentUser currentUser) =>
        currentUser.Role is { } role && RolePermissions.Has(role, Policies.DueDiligenceScreen);

    /// <summary>R16 for <paramref name="record"/>, from <paramref name="screenings"/> and <paramref name="hits"/> of its
    /// parties.</summary>
    public static RecordScreening Of(
        DueDiligenceRecord? record,
        IReadOnlyCollection<DueDiligenceScreening> screenings,
        IReadOnlyCollection<ScreeningHit> hits)
    {
        if (record is null)
        {
            return RecordScreening.None;
        }

        // Due-diligence-entities R32, R33: the persons in the current submission; a former party holds nothing.
        var submission = record.CurrentSubmission;
        var parties = record.PartiesIn(submission)
            .Where(party => party.Kind == PartyKind.Person)
            .Select(party =>
            {
                var current = submission.ParticularsOf(party);
                var own = screenings.Where(screening => screening.PartyId == party.Id).ToList();
                return new PartyScreening(
                    party,
                    current,
                    own.Where(screening => screening.Covers(current))
                        .OrderByDescending(screening => screening.AnsweredAt)
                        .ThenByDescending(screening => screening.Id)
                        .FirstOrDefault(),
                    own.Where(screening => screening.Status == ScreeningStatus.Pending)
                        .OrderBy(screening => screening.RequestedAt)
                        .ThenBy(screening => screening.Id)
                        .FirstOrDefault(),
                    hits.Where(hit => hit.PartyId == party.Id).ToList())
                {
                    UnderDueDiligence = submission.IsUnderDueDiligence(party)
                };
            })
            .ToList();
        return new RecordScreening(parties);
    }

    /// <summary>R16 for <paramref name="record"/>, with its screenings and hits read from the store.</summary>
    public static async Task<RecordScreening> LoadAsync(
        IApplicationDbContext db,
        DueDiligenceRecord? record,
        CancellationToken cancellationToken)
    {
        if (record is null)
        {
            return RecordScreening.None;
        }

        var (screenings, hits) = await ScreeningsAndHitsAsync(db, record.Id, cancellationToken);
        return Of(record, screenings, hits);
    }

    /// <summary>The screenings and the hits of the parties of a record, with the results and actions of each hit.</summary>
    public static async Task<(List<DueDiligenceScreening> Screenings, List<ScreeningHit> Hits)> ScreeningsAndHitsAsync(
        IApplicationDbContext db,
        int recordId,
        CancellationToken cancellationToken)
    {
        var screenings = await db.DueDiligenceScreenings.AsNoTracking()
            .Where(screening => screening.RecordId == recordId)
            .ToListAsync(cancellationToken);
        var hits = await db.ScreeningHits.AsNoTracking()
            .Include(hit => hit.Results)
            .Include(hit => hit.Actions)
            .Where(hit => hit.RecordId == recordId)
            .ToListAsync(cancellationToken);
        return (screenings, hits);
    }
}
