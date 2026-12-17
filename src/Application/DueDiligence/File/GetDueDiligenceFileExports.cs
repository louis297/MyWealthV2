using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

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
    int CopiesMissing)
{
    /// <summary>Due-diligence-reliance R28: <c>Whole</c> or <c>Reliance</c>.</summary>
    [System.Text.Json.Serialization.JsonPropertyOrder(-1)]
    public string Form { get; init; } = "Whole";

    /// <summary>Due-diligence-reliance R28: the arrangement of a reliance file, with the firm name it kept; null for a
    /// whole file.</summary>
    [System.Text.Json.Serialization.JsonPropertyOrder(-1)]
    public FileExportArrangementDto? Arrangement { get; init; }

    /// <summary>Due-diligence-reliance R28: the day the other firm asked, or null.</summary>
    [System.Text.Json.Serialization.JsonPropertyOrder(-1)]
    public DateOnly? RequestedOn { get; init; }
}

/// <summary>Due-diligence-reliance R28: the arrangement a reliance file was made for.</summary>
public sealed record FileExportArrangementDto(Guid Id, string FirmName);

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

public class GetDueDiligenceFileExportsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDueDiligenceFileExportsQuery, PagedList<DueDiligenceFileExportDto>>
{
    public async Task<PagedList<DueDiligenceFileExportDto>> Handle(
        GetDueDiligenceFileExportsQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var exports = db.DueDiligenceFileExports.AsNoTracking().Where(row => row.CustomerId == customer.Id);
        var totalCount = await exports.CountAsync(cancellationToken);
        var page = await exports
            .OrderByDescending(row => row.MadeAt).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var ids = page.Select(row => row.MadeByUserId).Distinct().ToList();
        var publicIds = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);

        // Due-diligence-reliance R28: the arrangement of a reliance file, with the firm name the row kept.
        var arrangementIds = page.Select(row => row.RelianceArrangementId).OfType<int>().Distinct().ToList();
        var arrangements = await db.RelianceArrangements.AsNoTracking()
            .Where(arrangement => arrangementIds.Contains(arrangement.Id))
            .ToDictionaryAsync(arrangement => arrangement.Id, arrangement => arrangement.PublicId, cancellationToken);
        return new PagedList<DueDiligenceFileExportDto>
        {
            Items = page
                .Select(row => new DueDiligenceFileExportDto(
                    row.PublicId,
                    new FileExportPersonDto(publicIds[row.MadeByUserId], row.MadeByName),
                    row.MadeAt,
                    row.Reason,
                    row.WithCopies,
                    row.CopiesIncluded,
                    row.CopiesMissing)
                {
                    Form = row.Form.ToString(),
                    Arrangement = row.RelianceArrangementId is { } arrangementId
                        ? new FileExportArrangementDto(arrangements[arrangementId], row.RelianceFirmName!)
                        : null,
                    RequestedOn = row.RequestedOn
                })
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
