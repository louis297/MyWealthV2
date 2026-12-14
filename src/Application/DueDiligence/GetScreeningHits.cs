using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R1, R44: <c>GET /screening-hits</c>, the hits of the caller's Tenant, the one seen
/// first at the top. <see cref="Status"/> and <see cref="Kind"/> are comma-separated names, or null for all.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
public sealed record GetScreeningHitsQuery(string? Status = null, string? Kind = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<ScreeningHitDto>>;

public class GetScreeningHitsQueryValidator : AbstractValidator<GetScreeningHitsQuery>
{
    public const string StatusMessage = "Status must name one or more of Open, NotAMatchProposed, NotAMatch and Match, comma-separated.";
    public const string KindMessage = "Kind must name one or more of PoliticallyExposedPerson and Sanctions, comma-separated.";

    public GetScreeningHitsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => ScreeningHitFilters.Names<ScreeningHitStatus>(status) is not null)
            .WithMessage(StatusMessage);
        RuleFor(query => query.Kind)
            .Must(kind => ScreeningHitFilters.Names<ScreeningHitKind>(kind) is not null)
            .WithMessage(KindMessage);
    }
}

/// <summary>R44: the names of a filter.</summary>
public static class ScreeningHitFilters
{
    /// <summary>The values a comma-separated list names, every one when it is null; null when a name is unknown.</summary>
    public static IReadOnlyList<T>? Names<T>(string? names)
        where T : struct, Enum
    {
        if (names is null)
        {
            return Enum.GetValues<T>();
        }

        var values = new List<T>();
        foreach (var name in names.Split(','))
        {
            var value = Enum.GetValues<T>().Where(candidate => candidate.ToString() == name.Trim()).ToList();
            if (value.Count != 1)
            {
                return null;
            }

            values.Add(value[0]);
        }

        return values;
    }
}

public class GetScreeningHitsQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetScreeningHitsQuery, PagedList<ScreeningHitDto>>
{
    public async Task<PagedList<ScreeningHitDto>> Handle(GetScreeningHitsQuery request, CancellationToken cancellationToken)
    {
        var statuses = ScreeningHitFilters.Names<ScreeningHitStatus>(request.Status)
                       ?? throw new ValidationException([new ValidationFailure("Status", GetScreeningHitsQueryValidator.StatusMessage)]);
        var kinds = ScreeningHitFilters.Names<ScreeningHitKind>(request.Kind)
                    ?? throw new ValidationException([new ValidationFailure("Kind", GetScreeningHitsQueryValidator.KindMessage)]);

        // The Tenant's filter keeps the list to the caller's firm.
        var query = db.ScreeningHits.AsNoTracking()
            .Where(hit => statuses.Contains(hit.Status) && kinds.Contains(hit.Kind));
        var total = await query.CountAsync(cancellationToken);
        var hits = await query
            .Include(hit => hit.Results)
            .OrderBy(hit => hit.FirstSeenAt)
            .ThenBy(hit => hit.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var partyIds = hits.Select(hit => hit.PartyId).Distinct().ToList();
        var recordIds = hits.Select(hit => hit.RecordId).Distinct().ToList();
        var parties = await db.DueDiligenceRecords.AsNoTracking()
            .SelectMany(record => record.Parties)
            .Where(party => partyIds.Contains(party.Id))
            .ToDictionaryAsync(party => party.Id, party => party.PublicId, cancellationToken);
        var customers = await db.DueDiligenceRecords.AsNoTracking()
            .Where(record => recordIds.Contains(record.Id))
            .Join(db.Users.IgnoreQueryFilters(), record => record.CustomerId, user => user.Id,
                (record, user) => new { record.Id, user.PublicId, user.Name })
            .ToDictionaryAsync(row => row.Id, row => new ScreeningCustomerDto(row.PublicId, row.Name), cancellationToken);
        var screenings = await db.DueDiligenceScreenings.AsNoTracking()
            .Where(screening => partyIds.Contains(screening.PartyId)
                                && screening.Kind == ScreeningKind.Provider
                                && screening.Status == ScreeningStatus.Answered)
            .ToListAsync(cancellationToken);
        var view = await ScreeningView.CreateAsync(db, parties, screenings, hits, cancellationToken);
        return new PagedList<ScreeningHitDto>
        {
            Items = hits
                .Select(hit => view.Hit(hit, withActions: false) with { Customer = customers[hit.RecordId] })
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
