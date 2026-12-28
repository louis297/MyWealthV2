using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R42: a released fund update as an Adviser and a Customer read it.</summary>
public sealed record ReleasedFundUpdateDto(DateOnly QuarterEnd, DateTimeOffset ReleasedAt);

/// <summary>Fund-update R42: the current releases of a fund with a unit, the latest quarter end first. Everybody of the Tenant who may read
/// a fund to deal in reads the same.</summary>
[Authorize(Policy = Policies.DealingInstructionsRead)]
public sealed record GetReleasedFundUpdatesQuery(Guid ManagedFundId, int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<ReleasedFundUpdateDto>>;

public class GetReleasedFundUpdatesQueryHandler : IRequestHandler<GetReleasedFundUpdatesQuery, PagedList<ReleasedFundUpdateDto>>
{
    public Task<PagedList<ReleasedFundUpdateDto>> Handle(GetReleasedFundUpdatesQuery request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Fund-update R43: the PDF of the current release of a quarter end, and of no other execution.</summary>
[Authorize(Policy = Policies.DealingInstructionsRead)]
public sealed record DownloadReleasedFundUpdateQuery(Guid ManagedFundId, string QuarterEnd, Guid? TenantId = null) : IRequest<ReleasedFundUpdatePdf>;

public sealed record ReleasedFundUpdatePdf(byte[] Content, string FileName);

public class DownloadReleasedFundUpdateQueryHandler : IRequestHandler<DownloadReleasedFundUpdateQuery, ReleasedFundUpdatePdf>
{
    public Task<ReleasedFundUpdatePdf> Handle(DownloadReleasedFundUpdateQuery request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
