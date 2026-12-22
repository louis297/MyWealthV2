using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R27: <c>GET /users/me/fact-find</c>, the caller's own fact find when the caller is a Customer; any
/// other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyFactFindQuery : IRequest<MyFactFindDto>;

public class GetMyFactFindQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyFactFindQuery, MyFactFindDto>
{
    public Task<MyFactFindDto> Handle(GetMyFactFindQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db.GetType().Name}, {currentUser.Role}");
}
