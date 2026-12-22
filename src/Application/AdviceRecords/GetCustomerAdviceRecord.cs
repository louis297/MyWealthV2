using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R37: <c>GET /users/customers/{customerId}/advice-records/{adviceRecordId}</c>.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public record GetCustomerAdviceRecordQuery(Guid CustomerId, Guid AdviceRecordId) : IRequest<AdviceRecordDto>;

public class GetCustomerAdviceRecordQueryHandler
    : IRequestHandler<GetCustomerAdviceRecordQuery, AdviceRecordDto>
{
    public async Task<AdviceRecordDto> Handle(GetCustomerAdviceRecordQuery request, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        throw new MyWealthV2.Application.Common.Exceptions.NotFoundException("Advice record", request.AdviceRecordId);
    }
}
