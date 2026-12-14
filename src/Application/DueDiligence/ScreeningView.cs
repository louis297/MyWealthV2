using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-screening §8.1: screenings and hits as the routes of §8 return them. It holds the public ids the items
/// name: of the parties, the people who acted and the restrictions a match set, and the numbers of the submissions.
/// </summary>
internal sealed class ScreeningView
{
    private readonly IReadOnlyDictionary<int, Guid> _parties;
    private readonly IReadOnlyDictionary<int, int> _submissions;
    private readonly IReadOnlyDictionary<int, Guid> _people;
    private readonly IReadOnlyDictionary<int, Guid> _restrictions;
    private readonly IReadOnlyDictionary<int, Guid> _hits;
    private readonly IReadOnlyList<DueDiligenceScreening> _screenings;

    private ScreeningView(
        IReadOnlyDictionary<int, Guid> parties,
        IReadOnlyDictionary<int, int> submissions,
        IReadOnlyDictionary<int, Guid> people,
        IReadOnlyDictionary<int, Guid> restrictions,
        IReadOnlyDictionary<int, Guid> hits,
        IReadOnlyList<DueDiligenceScreening> screenings)
    {
        _parties = parties;
        _submissions = submissions;
        _people = people;
        _restrictions = restrictions;
        _hits = hits;
        _screenings = screenings;
    }

    /// <summary>The view of <paramref name="screenings"/> and <paramref name="hits"/>; <paramref name="parties"/> maps
    /// the internal id of a party to its PublicId.</summary>
    public static async Task<ScreeningView> CreateAsync(
        IApplicationDbContext db,
        IReadOnlyDictionary<int, Guid> parties,
        IReadOnlyCollection<DueDiligenceScreening> screenings,
        IReadOnlyCollection<ScreeningHit> hits,
        CancellationToken cancellationToken)
    {
        var submissionIds = screenings.Select(screening => screening.SubmissionId).Distinct().ToList();
        var submissions = await db.DueDiligenceRecords.AsNoTracking()
            .SelectMany(record => record.Submissions)
            .Where(submission => submissionIds.Contains(submission.Id))
            .ToDictionaryAsync(submission => submission.Id, submission => submission.Number, cancellationToken);
        var peopleIds = screenings.Select(screening => screening.RequestedByUserId)
            .Concat(hits.SelectMany(hit => hit.Actions.Select(action => action.ByUserId)))
            .OfType<int>()
            .Distinct()
            .ToList();
        var people = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => peopleIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
        var restrictionIds = hits.Select(hit => hit.RestrictionId).OfType<int>().Distinct().ToList();
        var restrictions = await db.CustomerRestrictions.AsNoTracking()
            .Where(restriction => restrictionIds.Contains(restriction.Id))
            .ToDictionaryAsync(restriction => restriction.Id, restriction => restriction.PublicId, cancellationToken);
        return new ScreeningView(
            parties,
            submissions,
            people,
            restrictions,
            hits.ToDictionary(hit => hit.Id, hit => hit.PublicId),
            screenings.ToList());
    }

    /// <summary>§8.1: a screening, with the hits it carried (the screening read) or its results (R43).</summary>
    public ScreeningItemDto Screening(
        DueDiligenceScreening screening,
        PersonParticulars? current,
        IReadOnlyCollection<ScreeningHit> hits,
        bool withResults)
    {
        var particulars = screening.Particulars;
        var by = screening.RequestedByUserId is { } userId
            ? new ScreeningPersonDto(_people.GetValueOrDefault(userId), screening.RequestedByName!)
            : null;
        var own = screening.Kind == ScreeningKind.OwnSearch;
        var results = hits
            .SelectMany(hit => hit.Results.Where(result => result.ScreeningId == screening.Id).Select(result => (hit, result)))
            .OrderBy(entry => entry.hit.Id)
            .ToList();
        return new ScreeningItemDto(
            screening.PublicId,
            _parties[screening.PartyId],
            screening.Kind.ToString(),
            screening.Status.ToString(),
            screening.Trigger?.ToString(),
            new ScreenedDto(particulars.FirstName, particulars.MiddleNames, particulars.FamilyName, particulars.DateOfBirth),
            _submissions.GetValueOrDefault(screening.SubmissionId),
            current is not null && particulars == ScreenedParticulars.Of(current),
            screening.Connection,
            screening.RequestedAt,
            own ? null : by,
            screening.Attempts,
            screening.LastAttemptAt,
            screening.LastFailure?.ToString(),
            screening.AnsweredAt,
            screening.Reference,
            screening.MoreHits,
            screening.Searched,
            screening.SearchedOn,
            own ? by : null)
        {
            Hits = withResults ? null : results.Select(entry => entry.hit.PublicId).ToList(),
            Results = withResults
                ? results.Select(entry => new ScreeningResultDto(
                        entry.hit.PublicId,
                        entry.result.Kind.ToString(),
                        entry.result.Name,
                        entry.result.DateOfBirth,
                        entry.result.Country,
                        entry.result.ListName,
                        entry.result.Detail,
                        entry.result.Score))
                    .ToList()
                : null
        };
    }

    /// <summary>§8.1: a hit, with its actions unless <paramref name="withActions"/> is false (R44).</summary>
    public ScreeningHitDto Hit(ScreeningHit hit, bool withActions = true)
    {
        var content = hit.Content;
        return new ScreeningHitDto(
            hit.PublicId,
            _parties[hit.PartyId],
            hit.Kind.ToString(),
            hit.Source.ToString(),
            content.Name,
            content.DateOfBirth,
            content.Country,
            Domain.Instruments.Countries.NameOf(content.Country),
            content.ListName,
            content.Detail,
            content.Score,
            hit.Status.ToString(),
            hit.FirstSeenAt,
            hit.LastSeenAt,
            InLatestAnswer(hit),
            hit.RestrictionId is { } restriction ? _restrictions.GetValueOrDefault(restriction) : null,
            Convert.ToBase64String(hit.RowVersion ?? []))
        {
            Actions = withActions
                ? hit.Actions.OrderBy(action => action.Id).Select(action => new ScreeningHitActionDto(
                        action.Action.ToString(),
                        action.ByUserId is { } userId ? new ScreeningPersonDto(_people.GetValueOrDefault(userId), action.ByName!) : null,
                        action.At,
                        action.Note))
                    .ToList()
                : null
        };
    }

    /// <summary>§8.1: the hits of a party, those that are not decided first, then the newest first.</summary>
    public static IEnumerable<ScreeningHit> Ordered(IEnumerable<ScreeningHit> hits) =>
        hits.OrderBy(hit => hit.IsDecided)
            .ThenByDescending(hit => hit.FirstSeenAt)
            .ThenByDescending(hit => hit.Id);

    /// <summary>§8.1: false when the party's latest answered provider screening on the hit's connection did not
    /// return it; null for a hit of an own search.</summary>
    private bool? InLatestAnswer(ScreeningHit hit)
    {
        if (hit.Source == ScreeningKind.OwnSearch)
        {
            return null;
        }

        var latest = _screenings
            .Where(screening => screening.PartyId == hit.PartyId
                                && screening.Kind == ScreeningKind.Provider
                                && screening.Connection == hit.Connection
                                && screening.Status == ScreeningStatus.Answered)
            .OrderByDescending(screening => screening.AnsweredAt)
            .ThenByDescending(screening => screening.Id)
            .FirstOrDefault();
        return latest is not null && hit.Results.Any(result => result.ScreeningId == latest.Id);
    }

    /// <summary>The PublicId of a hit by its internal id.</summary>
    public Guid HitId(int id) => _hits[id];
}
