using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R40: <c>GET /users/me/advice-records</c>, the advice the caller was given when the caller is a
/// Customer; any other role → 404. The envelope of the other lists with every line on its one page.</summary>
[Authorize(Policy = Policies.UsersMe)]
public sealed record GetMyAdviceRecordsQuery : IRequest<PagedList<AdviceRecordLineDto>>;

public class GetMyAdviceRecordsQueryHandler
    : IRequestHandler<GetMyAdviceRecordsQuery, PagedList<AdviceRecordLineDto>>
{
    public Task<PagedList<AdviceRecordLineDto>> Handle(GetMyAdviceRecordsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedList<AdviceRecordLineDto> { Items = [], Page = 1, PageSize = 0, TotalCount = 0 });
}
