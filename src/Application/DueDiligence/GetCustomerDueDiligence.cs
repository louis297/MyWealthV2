using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R1, R20, R21: <c>GET /users/customers/{customerId}/due-diligence</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetCustomerDueDiligenceQuery(Guid CustomerId) : IRequest<DueDiligenceDto>;

public class GetCustomerDueDiligenceQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerDueDiligenceQuery, DueDiligenceDto>
{
    public async Task<DueDiligenceDto> Handle(GetCustomerDueDiligenceQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        return await DueDiligenceReader.ItemAsync(
            db,
            customer.Id,
            DueDiligenceReader.ReadsRating(currentUser),
            ScreeningReader.ReadsScreening(currentUser),
            ReviewReader.ReadsAlerts(currentUser),
            cancellationToken);
    }
}
