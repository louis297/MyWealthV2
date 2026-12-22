using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Advice-records R41, fact-finds R34: <c>GET /users/me/fact-find/versions/{number}</c>, a version of the caller's own
/// fact find when the caller is a Customer; any other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyFactFindVersionQuery(int Number) : IRequest<MyFactFindVersionDto>;

public class GetMyFactFindVersionQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyFactFindVersionQuery, MyFactFindVersionDto>
{
    public async Task<MyFactFindVersionDto> Handle(GetMyFactFindVersionQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.Customer || currentUser.Person is not { } person)
        {
            throw new NotFoundException("Fact find", currentUser.PublicId ?? Guid.Empty);
        }

        var item = await FactFindReader.ReadVersionAsync(db, person, request.Number, cancellationToken);
        return new MyFactFindVersionDto(
            item.Version, item.Situation, item.Needs, item.Experience, item.Goals, item.Missing, item.Totals,
            item.UpdatedAt, item.Kept, item.Versions);
    }
}
