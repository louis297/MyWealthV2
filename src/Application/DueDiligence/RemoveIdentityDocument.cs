using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R14: <c>DELETE …/due-diligence/documents/{documentId}</c>. It carries the ids of
/// the path only, which is all the request log prints (R38).</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record RemoveIdentityDocumentCommand(Guid CustomerId, Guid DocumentId) : IRequest;

public class RemoveIdentityDocumentCommandHandler
    : IRequestHandler<RemoveIdentityDocumentCommand>
{
    public Task Handle(RemoveIdentityDocumentCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
