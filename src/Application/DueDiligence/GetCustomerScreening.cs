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

public class GetCustomerScreeningQueryHandler
    : IRequestHandler<GetCustomerScreeningQuery, ScreeningReadDto>
{
    public async Task<ScreeningReadDto> Handle(GetCustomerScreeningQuery request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}

public class GetCustomerScreeningsQueryHandler
    : IRequestHandler<GetCustomerScreeningsQuery, PagedList<ScreeningItemDto>>
{
    public Task<PagedList<ScreeningItemDto>> Handle(GetCustomerScreeningsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
