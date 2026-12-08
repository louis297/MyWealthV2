using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Reports.Queries.GetReportBatches;

/// <summary>Report-batches R23: the batches of the caller's Tenant, newest first.</summary>
[Authorize(Policy = Policies.ReportsTenantRead)]
public record GetReportBatchesQuery(int Page = 1, int PageSize = 20, Guid? ReportId = null) : IRequest<PagedList<ReportBatchDto>>;

public class GetReportBatchesQueryHandler : IRequestHandler<GetReportBatchesQuery, PagedList<ReportBatchDto>>
{
    public Task<PagedList<ReportBatchDto>> Handle(GetReportBatchesQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Report-batches R24: one batch of the caller's Tenant.</summary>
[Authorize(Policy = Policies.ReportsTenantRead)]
public record GetReportBatchQuery(Guid Id) : IRequest<ReportBatchDto>;

public class GetReportBatchQueryHandler : IRequestHandler<GetReportBatchQuery, ReportBatchDto>
{
    public Task<ReportBatchDto> Handle(GetReportBatchQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Report-batches R25: the items of a batch, by the Customer's name.</summary>
[Authorize(Policy = Policies.ReportsTenantRead)]
public record GetReportBatchItemsQuery(Guid Id, int Page = 1, int PageSize = 20, string? Status = null)
    : IRequest<PagedList<ReportBatchItemDto>>;

public class GetReportBatchItemsQueryHandler : IRequestHandler<GetReportBatchItemsQuery, PagedList<ReportBatchItemDto>>
{
    public Task<PagedList<ReportBatchItemDto>> Handle(GetReportBatchItemsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
