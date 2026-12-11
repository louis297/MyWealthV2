using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R24: <c>GET /users/me/due-diligence</c>, the caller's own particulars and what is
/// missing when the caller is a Customer; any other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyDueDiligenceQuery : IRequest<MyDueDiligenceDto>;

public class GetMyDueDiligenceQueryHandler : IRequestHandler<GetMyDueDiligenceQuery, MyDueDiligenceDto>
{
    public Task<MyDueDiligenceDto> Handle(GetMyDueDiligenceQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
