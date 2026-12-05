using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Performance.Queries.GetCustomerPerformance;

/// <summary>Customer-performance R1, R19–R21: the returns of all Custodial accounts of one Customer over a period of
/// days, in the Tenant's reporting currency.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetCustomerPerformanceQuery(Guid CustomerId, string? From, string? To) : IRequest<CustomerPerformanceDto>;

public class GetCustomerPerformanceQueryHandler : IRequestHandler<GetCustomerPerformanceQuery, CustomerPerformanceDto>
{
    public Task<CustomerPerformanceDto> Handle(GetCustomerPerformanceQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new CustomerPerformanceDto(
            request.CustomerId, string.Empty, string.Empty, null, null, null, null, null, null, null, null, null, null, [], [], []));
}
