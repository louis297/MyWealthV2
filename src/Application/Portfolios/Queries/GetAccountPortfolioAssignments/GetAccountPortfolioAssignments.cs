using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Portfolios.Queries.GetAccountPortfolioAssignments;

/// <summary>Advice-assignments R19: <c>GET /accounts/{id}/portfolio/assignments</c>.</summary>
[Authorize(Policy = Policies.PortfoliosRead)]
public sealed record GetAccountPortfolioAssignmentsQuery(Guid AccountId) : IRequest<IReadOnlyList<PortfolioAssignmentDto>>;

public sealed record PortfolioAssignmentDto(Guid Id);

public class GetAccountPortfolioAssignmentsQueryHandler
    : IRequestHandler<GetAccountPortfolioAssignmentsQuery, IReadOnlyList<PortfolioAssignmentDto>>
{
    public Task<IReadOnlyList<PortfolioAssignmentDto>> Handle(
        GetAccountPortfolioAssignmentsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
