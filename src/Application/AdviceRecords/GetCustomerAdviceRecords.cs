using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: <c>GET /users/customers/{customerId}/advice-records</c>, those of one Customer.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetCustomerAdviceRecordsQuery(
    Guid CustomerId, string? Status = null, string? Decision = null, string? ProfileMatch = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<AdviceRecordLineDto>>, IAdviceRecordListQuery;

public class GetCustomerAdviceRecordsQueryValidator : AdviceRecordListQueryValidator<GetCustomerAdviceRecordsQuery>;

public class GetCustomerAdviceRecordsQueryHandler
    : IRequestHandler<GetCustomerAdviceRecordsQuery, PagedList<AdviceRecordLineDto>>
{
    public Task<PagedList<AdviceRecordLineDto>> Handle(GetCustomerAdviceRecordsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<AdviceRecordLineDto>
        {
            Items = [], Page = request.Page, PageSize = request.PageSize, TotalCount = 0
        });
}
