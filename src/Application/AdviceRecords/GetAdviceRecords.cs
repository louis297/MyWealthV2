using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R39: <c>GET /advice-records</c>, those of the Customers in the caller's scope: the Tenant's for a
/// TenantAdmin and a ComplianceOfficer, those assigned today for an Adviser, whoever wrote them.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetAdviceRecordsQuery(
    string? Status = null,
    string? Decision = null,
    string? ProfileMatch = null,
    string? Disclosure = null,
    Guid? CustomerId = null,
    int Page = 1,
    int PageSize = 20)
    : IRequest<PagedList<AdviceRecordLineDto>>, IAdviceRecordListQuery;

public class GetAdviceRecordsQueryValidator : AdviceRecordListQueryValidator<GetAdviceRecordsQuery>;

public class GetAdviceRecordsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviceRecordsQuery, PagedList<AdviceRecordLineDto>>
{
    public Task<PagedList<AdviceRecordLineDto>> Handle(GetAdviceRecordsQuery request, CancellationToken cancellationToken)
    {
        // An id the caller cannot see gives an empty list, as on the other lists of the firm.
        var adviserId = CustomerScope.AssignedAdviserInternalId(currentUser);
        var records = db.AdviceRecords.Where(row =>
            row.TenantId == currentUser.TenantId
            && db.Users.Any(user => user.Id == row.CustomerId
                                    && (adviserId == null || user.AdviserId == adviserId)
                                    && (request.CustomerId == null || user.PublicId == request.CustomerId)));
        return AdviceRecordLists.PageAsync(db, records, request, cancellationToken);
    }
}
