using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R33: <c>GET …/due-diligence/documents/{documentId}/reads</c>, for a TenantAdmin
/// only, newest first. It also answers for a removed document.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.DueDiligenceManage)]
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

public class GetIdentityDocumentReadsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetIdentityDocumentReadsQuery, PagedList<DocumentReadDto>>
{
    public async Task<PagedList<DocumentReadDto>> Handle(
        GetIdentityDocumentReadsQuery request,
        CancellationToken cancellationToken)
    {
        var (_, document) = await EvidenceReader.DocumentAsync(
            db, currentUser, request.CustomerId, request.DocumentId, tracked: false, cancellationToken,
            includeRemoved: true);
        var reads = db.DocumentReads.AsNoTracking().Where(read => read.DocumentId == document.Id);
        var totalCount = await reads.CountAsync(cancellationToken);
        var page = await reads
            .OrderByDescending(read => read.ReadAt).ThenByDescending(read => read.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var people = await EvidenceReader.PeopleAsync(db, page.Select(read => read.ReadByUserId), cancellationToken);
        var files = document.Files.ToDictionary(file => file.Id, file => file.PublicId);
        return new PagedList<DocumentReadDto>
        {
            Items = page
                .Select(read => new DocumentReadDto(
                    read.Kind.ToString(),
                    read.FileId is { } fileId ? files[fileId] : null,
                    people[read.ReadByUserId],
                    read.ReadAt))
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
