using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-document R32: <c>GET /users/me/advice-records/{adviceRecordId}/document</c>, the file of a record that the
/// caller reads. The access follows the record: any other record, and a record with no file yet → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public sealed record GetMyAdviceDocumentQuery(Guid AdviceRecordId) : IRequest<AdviceDocumentFile>;

public sealed record AdviceDocumentFile(byte[] Content, string FileName);

public class GetMyAdviceDocumentQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, IReportFileStore files)
    : IRequestHandler<GetMyAdviceDocumentQuery, AdviceDocumentFile>
{
    public async Task<AdviceDocumentFile> Handle(GetMyAdviceDocumentQuery request, CancellationToken cancellationToken)
    {
        var customer = MyAdviceRecords.Caller(currentUser);
        var read = await MyAdviceRecords.Of(db, customer).AnyAsync(row => row.PublicId == request.AdviceRecordId, cancellationToken);
        var document = read
            ? await AdviceDocuments.OfRecordAsync(db, customer.TenantId!.Value, request.AdviceRecordId, cancellationToken)
            : null;
        var content = document is { Status: "Succeeded", ResultStorageKey: { } key }
            ? await files.ReadAsync(key, cancellationToken)
            : null;
        return content is null
            ? throw new NotFoundException("Advice document", request.AdviceRecordId)
            : new AdviceDocumentFile(content, $"advice-{AdviceDocuments.ReferenceOf(request.AdviceRecordId)}.pdf");
    }
}
