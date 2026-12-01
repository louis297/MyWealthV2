using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Queries;

/// <summary>List the advisory fee schedules of one tenant, by currency then first day (advisory-fee-accrual R8).</summary>
[Authorize(Policy = Policies.FeesRead)]
public record GetAdvisoryFeeSchedulesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Currency = null,
    Guid? TenantId = null)
    : IRequest<PagedList<AdvisoryFeeScheduleDto>>;

public class GetAdvisoryFeeSchedulesQueryHandler : IRequestHandler<GetAdvisoryFeeSchedulesQuery, PagedList<AdvisoryFeeScheduleDto>>
{
    public Task<PagedList<AdvisoryFeeScheduleDto>> Handle(GetAdvisoryFeeSchedulesQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>One advisory fee schedule by PublicId (advisory-fee-accrual R8).</summary>
[Authorize(Policy = Policies.FeesRead)]
public record GetAdvisoryFeeScheduleByIdQuery(Guid Id) : IRequest<AdvisoryFeeScheduleDto>;

public class GetAdvisoryFeeScheduleByIdQueryHandler : IRequestHandler<GetAdvisoryFeeScheduleByIdQuery, AdvisoryFeeScheduleDto>
{
    public Task<AdvisoryFeeScheduleDto> Handle(GetAdvisoryFeeScheduleByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
