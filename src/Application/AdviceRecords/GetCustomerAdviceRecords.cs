using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: <c>GET /users/customers/{customerId}/advice-records</c>, those of one Customer.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetCustomerAdviceRecordsQuery(
    Guid CustomerId,
    string? Status = null,
    string? Decision = null,
    string? ProfileMatch = null,
    string? Disclosure = null,
    int Page = 1,
    int PageSize = 20)
    : IRequest<PagedList<AdviceRecordLineDto>>, IAdviceRecordListQuery;

public class GetCustomerAdviceRecordsQueryValidator : AdviceRecordListQueryValidator<GetCustomerAdviceRecordsQuery>;

public class GetCustomerAdviceRecordsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerAdviceRecordsQuery, PagedList<AdviceRecordLineDto>>
{
    public async Task<PagedList<AdviceRecordLineDto>> Handle(
        GetCustomerAdviceRecordsQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        return await AdviceRecordLists.PageAsync(db, AdviceRecordReader.Of(db, customer), request, cancellationToken);
    }
}
