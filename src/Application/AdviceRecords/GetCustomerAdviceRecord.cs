using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R37: <c>GET /users/customers/{customerId}/advice-records/{adviceRecordId}</c>.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public record GetCustomerAdviceRecordQuery(Guid CustomerId, Guid AdviceRecordId) : IRequest<AdviceRecordDto>;

public class GetCustomerAdviceRecordQueryHandler(
    IApplicationDbContext db, ICurrentUser currentUser, GoalProjectionReader projections)
    : IRequestHandler<GetCustomerAdviceRecordQuery, AdviceRecordDto>
{
    public async Task<AdviceRecordDto> Handle(GetCustomerAdviceRecordQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var record = await AdviceRecordReader.StoredAsync(db, customer, request.AdviceRecordId, cancellationToken);
        return await AdviceRecordReader.ItemAsync(db, projections, record, cancellationToken);
    }
}
