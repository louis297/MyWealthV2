using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-document R32: <c>GET /users/me/advice-records/{adviceRecordId}/document</c>, the file of a record that the
/// caller reads.</summary>
[Authorize(Policy = Policies.UsersMe)]
public sealed record GetMyAdviceDocumentQuery(Guid AdviceRecordId) : IRequest<AdviceDocumentFile>;

public sealed record AdviceDocumentFile(byte[] Content, string FileName);

public class GetMyAdviceDocumentQueryHandler : IRequestHandler<GetMyAdviceDocumentQuery, AdviceDocumentFile>
{
    public Task<AdviceDocumentFile> Handle(GetMyAdviceDocumentQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new AdviceDocumentFile([], "advice.pdf"));
}
