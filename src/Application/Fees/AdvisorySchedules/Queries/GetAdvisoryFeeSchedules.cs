using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Queries;

/// <summary>List the advisory fee schedules of one tenant, by currency then first day (advisory-fee-accrual R8).</summary>
[Authorize(Policy = Policies.FeesRead)]
public record GetAdvisoryFeeSchedulesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Currency = null,
    Guid? TenantId = null)
    : IRequest<PagedList<AdvisoryFeeScheduleDto>>;

public class GetAdvisoryFeeSchedulesQueryValidator : AbstractValidator<GetAdvisoryFeeSchedulesQuery>
{
    public GetAdvisoryFeeSchedulesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).NotEmpty().WithMessage("TenantId is required.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId)
                .Must(tenantId => tenantId is null)
                .WithMessage("TenantId cannot be set.");
        });
    }
}

public class GetAdvisoryFeeSchedulesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetAdvisoryFeeSchedulesQuery, PagedList<AdvisoryFeeScheduleDto>>
{
    public async Task<PagedList<AdvisoryFeeScheduleDto>> Handle(
        GetAdvisoryFeeSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        var tenant = await PortfolioTenant.ResolveAsync(db, currentUser, request.TenantId, cancellationToken);
        var query = db.AdvisoryFeeSchedules.IgnoreQueryFilters().AsNoTracking().Where(schedule => schedule.TenantId == tenant.Id);
        if (!string.IsNullOrWhiteSpace(request.Currency))
        {
            var code = request.Currency.Trim().ToUpperInvariant();
            query = query.Where(schedule => schedule.Currency == code);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var schedules = await query
            .Include(schedule => schedule.BandRows)
            .OrderBy(schedule => schedule.Currency)
            .ThenBy(schedule => schedule.EffectiveFrom)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var today = AdvisoryFeeScheduleRules.Today(time);

        return new PagedList<AdvisoryFeeScheduleDto>
        {
            Items = schedules.Select(schedule => AdvisoryFeeScheduleDto.From(schedule, today)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>One advisory fee schedule by PublicId (advisory-fee-accrual R8).</summary>
[Authorize(Policy = Policies.FeesRead)]
public record GetAdvisoryFeeScheduleByIdQuery(Guid Id) : IRequest<AdvisoryFeeScheduleDto>;

public class GetAdvisoryFeeScheduleByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetAdvisoryFeeScheduleByIdQuery, AdvisoryFeeScheduleDto>
{
    public async Task<AdvisoryFeeScheduleDto> Handle(GetAdvisoryFeeScheduleByIdQuery request, CancellationToken cancellationToken)
    {
        var schedule = await AdvisoryFeeScheduleRules.LoadAsync(db, currentUser, request.Id, tracking: false, cancellationToken);
        return AdvisoryFeeScheduleDto.From(schedule, AdvisoryFeeScheduleRules.Today(time));
    }
}
