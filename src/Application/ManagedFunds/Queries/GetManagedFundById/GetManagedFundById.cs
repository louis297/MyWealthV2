using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Queries.GetManagedFundById;

/// <summary>Managed funds R8: one fund with its accounts, its bank accounts and its safekeeping accounts.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetManagedFundByIdQuery(Guid Id) : IRequest<ManagedFundDetailDto>;

public class GetManagedFundByIdQueryHandler : IRequestHandler<GetManagedFundByIdQuery, ManagedFundDetailDto>
{
    public Task<ManagedFundDetailDto> Handle(GetManagedFundByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
