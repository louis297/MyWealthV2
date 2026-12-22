using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: <c>GET /advice-records</c>, those of the Customers in the caller's scope: the Tenant's for a
/// TenantAdmin and a ComplianceOfficer, those assigned today for an Adviser, whoever wrote them.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetAdviceRecordsQuery(
    string? Status = null,
    string? Decision = null,
    string? ProfileMatch = null,
    Guid? CustomerId = null,
    int Page = 1,
    int PageSize = 20)
    : IRequest<PagedList<AdviceRecordLineDto>>, IAdviceRecordListQuery;

public class GetAdviceRecordsQueryValidator : AdviceRecordListQueryValidator<GetAdviceRecordsQuery>;

public class GetAdviceRecordsQueryHandler
    : IRequestHandler<GetAdviceRecordsQuery, PagedList<AdviceRecordLineDto>>
{
    public Task<PagedList<AdviceRecordLineDto>> Handle(GetAdviceRecordsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<AdviceRecordLineDto>
        {
            Items = [], Page = request.Page, PageSize = request.PageSize, TotalCount = 0
        });
}
