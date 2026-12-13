using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1, R32, R34: <c>GET …/due-diligence/documents/{documentId}</c>, the one response that holds a
/// full document number. A query, because it returns what the caller asked for; the row it writes is the platform's own
/// record of the asking, committed before anything is returned.
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetIdentityDocumentQuery(Guid CustomerId, Guid DocumentId) : IRequest<IdentityDocumentDto>;

public class GetIdentityDocumentQueryHandler
    : IRequestHandler<GetIdentityDocumentQuery, IdentityDocumentDto>
{
    public Task<IdentityDocumentDto> Handle(GetIdentityDocumentQuery request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
