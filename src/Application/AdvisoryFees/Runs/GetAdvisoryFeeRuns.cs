using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R28: a Tenant's runs, newest start first.</summary>
[Authorize(Policy = Policies.AdvisoryFeeRunsRead)]
public record GetAdvisoryFeeRunsQuery(
    int Page = 1,
    int PageSize = 20,
    Guid? TenantId = null,
    string? Trigger = null,
    string? From = null,
    string? To = null) : IRequest<PagedList<AdvisoryFeeRunDto>>;

public class GetAdvisoryFeeRunsQueryHandler : IRequestHandler<GetAdvisoryFeeRunsQuery, PagedList<AdvisoryFeeRunDto>>
{
    public Task<PagedList<AdvisoryFeeRunDto>> Handle(GetAdvisoryFeeRunsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Advisory-fee-accrual R28: one run of the current Tenant (TenantAdmin) or of any Tenant (SystemAdmin).</summary>
[Authorize(Policy = Policies.AdvisoryFeeRunsRead)]
public record GetAdvisoryFeeRunByIdQuery(Guid Id) : IRequest<AdvisoryFeeRunDto>;

public class GetAdvisoryFeeRunByIdQueryHandler : IRequestHandler<GetAdvisoryFeeRunByIdQuery, AdvisoryFeeRunDto>
{
    public Task<AdvisoryFeeRunDto> Handle(GetAdvisoryFeeRunByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
