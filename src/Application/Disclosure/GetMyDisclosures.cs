using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R38: <c>GET /users/me/disclosures</c>, what the caller was given when the caller is a Customer;
/// any other role → 404. A withdrawn line was recorded by mistake and is not here.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyDisclosuresQuery : IRequest<MyDisclosuresDto>;

public class GetMyDisclosuresQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyDisclosuresQuery, MyDisclosuresDto>
{
    public Task<MyDisclosuresDto> Handle(GetMyDisclosuresQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}

/// <summary>Advice-disclosure R1, R12, R38: <c>GET /users/me/disclosures/{disclosureId}</c>, one line of
/// <see cref="GetMyDisclosuresQuery"/>; any other → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyDisclosureLineQuery(Guid DisclosureId) : IRequest<MyDisclosureDto>;

public class GetMyDisclosureLineQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyDisclosureLineQuery, MyDisclosureDto>
{
    public Task<MyDisclosureDto> Handle(GetMyDisclosureLineQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}
