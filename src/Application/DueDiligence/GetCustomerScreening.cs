using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R1, R42: <c>GET /users/customers/{customerId}/due-diligence/screening</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
public sealed record GetCustomerScreeningQuery(Guid CustomerId) : IRequest<ScreeningReadDto>;

/// <summary>Due-diligence-screening R1, R43: <c>GET /users/customers/{customerId}/due-diligence/screenings</c>, every
/// screening of the record's parties, newest first, with what each answer carried.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
public sealed record GetCustomerScreeningsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<ScreeningItemDto>>;

public class GetCustomerScreeningsQueryValidator : AbstractValidator<GetCustomerScreeningsQuery>
{
    public GetCustomerScreeningsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetCustomerScreeningQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IScreeningConnections connections)
    : IRequestHandler<GetCustomerScreeningQuery, ScreeningReadDto>
{
    public async Task<ScreeningReadDto> Handle(GetCustomerScreeningQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == customer.TenantId, cancellationToken);
        var settings = tenant.Screening;
        var provider = settings.Connection is { } connection
            ? new ScreeningProviderDto(
                connection,
                connections.Find(connection)?.Country,
                Domain.Instruments.Countries.NameOf(connections.Find(connection)?.Country))
            : null;
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        if (record is null)
        {
            return new ScreeningReadDto(provider, settings.ApprovalWaits, settings.RepeatDays, false, []);
        }

        var (screenings, hits) = await ScreeningReader.ScreeningsAndHitsAsync(db, record.Id, cancellationToken);
        var screening = ScreeningReader.Of(record, screenings, hits);
        var view = await ScreeningView.CreateAsync(
            db, record.Parties.ToDictionary(party => party.Id, party => party.PublicId), screenings, hits, cancellationToken);
        var parties = screening.Parties
            .Select(party => new ScreeningPartyDto(
                party.Party.PublicId,
                party.Screened,
                party.Covering is { } covering ? view.Screening(covering, party.Current, hits, withResults: false) : null,
                party.Pending is { } pending ? view.Screening(pending, party.Current, hits, withResults: false) : null,
                ScreeningView.Ordered(party.Hits).Select(hit => view.Hit(hit)).ToList())
            {
                UnderDueDiligence = party.UnderDueDiligence
            })
            .ToList();
        return new ScreeningReadDto(provider, settings.ApprovalWaits, settings.RepeatDays, screening.Screened, parties);
    }
}

public class GetCustomerScreeningsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerScreeningsQuery, PagedList<ScreeningItemDto>>
{
    public async Task<PagedList<ScreeningItemDto>> Handle(GetCustomerScreeningsQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        if (record is null)
        {
            return new PagedList<ScreeningItemDto> { Items = [], Page = request.Page, PageSize = request.PageSize, TotalCount = 0 };
        }

        var (screenings, hits) = await ScreeningReader.ScreeningsAndHitsAsync(db, record.Id, cancellationToken);
        var view = await ScreeningView.CreateAsync(
            db, record.Parties.ToDictionary(party => party.Id, party => party.PublicId), screenings, hits, cancellationToken);
        var parties = record.Parties.ToDictionary(party => party.Id);
        var ordered = screenings
            .OrderByDescending(screening => screening.RequestedAt)
            .ThenByDescending(screening => screening.Id)
            .ToList();
        var items = ordered
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(screening => view.Screening(
                screening,
                record.CurrentSubmission.ParticularsOf(parties[screening.PartyId]),
                hits,
                withResults: true))
            .ToList();
        return new PagedList<ScreeningItemDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = ordered.Count
        };
    }
}
