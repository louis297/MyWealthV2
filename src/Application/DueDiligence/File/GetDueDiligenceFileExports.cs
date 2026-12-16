using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>R17: a person as the record of a file made kept them.</summary>
public sealed record FileExportPersonDto(Guid Id, string Name);

/// <summary>R17: the record of a file made.</summary>
public sealed record DueDiligenceFileExportDto(
    Guid Id,
    FileExportPersonDto MadeBy,
    DateTimeOffset MadeAt,
    string Reason,
    bool Copies,
    int CopiesIncluded,
    int CopiesMissing);

/// <summary>Due-diligence-file-and-register R17: <c>GET /users/customers/{customerId}/due-diligence/file/exports</c>,
/// the newest first.</summary>
[Authorize(Policy = Policies.DueDiligenceFile)]
public sealed record GetDueDiligenceFileExportsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<DueDiligenceFileExportDto>>;

public class GetDueDiligenceFileExportsQueryValidator : AbstractValidator<GetDueDiligenceFileExportsQuery>
{
    public GetDueDiligenceFileExportsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetDueDiligenceFileExportsQueryHandler
    : IRequestHandler<GetDueDiligenceFileExportsQuery, PagedList<DueDiligenceFileExportDto>>
{
    public Task<PagedList<DueDiligenceFileExportDto>> Handle(
        GetDueDiligenceFileExportsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
