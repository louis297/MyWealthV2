using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R27: <c>GET /users/me/fact-find</c>, the caller's own fact find when the caller is a Customer; any
/// other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyFactFindQuery : IRequest<MyFactFindDto>;

public class GetMyFactFindQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IMarketData marketData,
    IFxRate fxRates,
    ICurrencyCatalog currencies,
    TimeProvider time)
    : IRequestHandler<GetMyFactFindQuery, MyFactFindDto>
{
    public async Task<MyFactFindDto> Handle(GetMyFactFindQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.Customer || currentUser.Person is not { } person)
        {
            throw new NotFoundException("Fact find", currentUser.PublicId ?? Guid.Empty);
        }

        var netWorth = await NetWorthReader.ReadAsync(
            db, marketData, fxRates, currencies, time, person.TenantId!.Value, person.Id, assignedAdviserId: null, cancellationToken);
        var item = await FactFindReader.ReadAsync(db, person, netWorth, cancellationToken);
        return new MyFactFindDto(
            item.Version, item.Situation, item.Needs, item.Experience, item.Goals, item.Missing, item.Totals,
            item.NetWorth, item.UpdatedAt, item.Kept, item.Versions);
    }
}
