using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Performance.Queries.GetAccountPerformance;

/// <summary>Account-performance R1, R24–R26: the returns of one Account over a period of days.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountPerformanceQuery(Guid AccountId, string? From, string? To) : IRequest<AccountPerformanceDto>;

public class GetAccountPerformanceQueryHandler : IRequestHandler<GetAccountPerformanceQuery, AccountPerformanceDto>
{
    public Task<AccountPerformanceDto> Handle(GetAccountPerformanceQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new AccountPerformanceDto(
            request.AccountId, string.Empty, string.Empty, null, null, null, null, null, null, null, null, null, null, [], []));
}
