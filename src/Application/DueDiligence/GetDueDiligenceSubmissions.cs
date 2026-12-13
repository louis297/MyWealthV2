using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-decision R40, R41: <c>GET …/due-diligence/submissions</c>, newest number first.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetDueDiligenceSubmissionsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<DueDiligenceSubmissionDto>>;

/// <summary>Due-diligence-decision R40, R41: <c>GET …/due-diligence/submissions/{number}</c>, with its content.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetDueDiligenceSubmissionQuery(Guid CustomerId, int Number) : IRequest<DueDiligenceSubmissionItemDto>;

public class GetDueDiligenceSubmissionsQueryHandler
    : IRequestHandler<GetDueDiligenceSubmissionsQuery, PagedList<DueDiligenceSubmissionDto>>
{
    public Task<PagedList<DueDiligenceSubmissionDto>> Handle(GetDueDiligenceSubmissionsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class GetDueDiligenceSubmissionQueryHandler
    : IRequestHandler<GetDueDiligenceSubmissionQuery, DueDiligenceSubmissionItemDto>
{
    public Task<DueDiligenceSubmissionItemDto> Handle(GetDueDiligenceSubmissionQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
