using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R33: <c>GET …/due-diligence/documents/{documentId}/reads</c>, for a TenantAdmin
/// only, newest first. It also answers for a removed document.</summary>
[Authorize(Policy = Policies.CustomersManage)]
public record GetIdentityDocumentReadsQuery(Guid CustomerId, Guid DocumentId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<DocumentReadDto>>;

public class GetIdentityDocumentReadsQueryValidator : AbstractValidator<GetIdentityDocumentReadsQuery>
{
    public GetIdentityDocumentReadsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetIdentityDocumentReadsQueryHandler
    : IRequestHandler<GetIdentityDocumentReadsQuery, PagedList<DocumentReadDto>>
{
    public Task<PagedList<DocumentReadDto>> Handle(
        GetIdentityDocumentReadsQuery request,
        CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
