using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Users.ComplianceOfficers;

/// <summary>Compliance-role R5, R29: the list of the officers; a class, so that a log line prints no search text.</summary>
[Authorize(Policy = Policies.ComplianceOfficersManage)]
public class GetComplianceOfficersQuery : IRequest<PagedList<ComplianceOfficerDto>>
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public string? TenantId { get; init; }

    public string? EnabledOnly { get; init; }

    public string? Search { get; init; }
}

public class GetComplianceOfficersQueryValidator : AbstractValidator<GetComplianceOfficersQuery>
{
    public GetComplianceOfficersQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.EnabledOnly)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("enabledOnly must be true or false.");
        RuleFor(query => query.TenantId)
            .Must(value => value is null || Guid.TryParse(value, out _))
            .WithMessage("tenantId must be a tenant PublicId.");
    }
}

public class GetComplianceOfficersQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetComplianceOfficersQuery, PagedList<ComplianceOfficerDto>>
{
    public async Task<PagedList<ComplianceOfficerDto>> Handle(
        GetComplianceOfficersQuery request,
        CancellationToken cancellationToken)
    {
        var query =
            from user in db.Users.AsNoTracking()
            join tenant in db.Tenants.AsNoTracking() on user.TenantId equals tenant.Id
            where user.Role == UserRole.ComplianceOfficer
            select new { user, tenant };

        if (Guid.TryParse(request.TenantId, out var tenantPublicId))
        {
            query = query.Where(row => row.tenant.PublicId == tenantPublicId);
        }

        if (bool.TryParse(request.EnabledOnly, out var enabledOnly) && enabledOnly)
        {
            query = query.Where(row => row.user.IsActive);
        }

        var search = request.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            if (Guid.TryParse(search, out var publicId))
            {
                query = query.Where(row =>
                    row.user.PublicId == publicId
                    || row.user.Name.Contains(search)
                    || row.user.Email.Contains(search));
            }
            else
            {
                query = query.Where(row => row.user.Name.Contains(search) || row.user.Email.Contains(search));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(row => row.user.Name)
            .ThenBy(row => row.user.Email)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedList<ComplianceOfficerDto>
        {
            Items = items.Select(row => ComplianceOfficerDto.From(row.user, row.tenant)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

[Authorize(Policy = Policies.ComplianceOfficersManage)]
public record GetComplianceOfficerByIdQuery(Guid Id) : IRequest<ComplianceOfficerDto>;

public class GetComplianceOfficerByIdQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetComplianceOfficerByIdQuery, ComplianceOfficerDto>
{
    public async Task<ComplianceOfficerDto> Handle(GetComplianceOfficerByIdQuery request, CancellationToken cancellationToken)
    {
        var row = await (
                      from user in db.Users.AsNoTracking()
                      join tenant in db.Tenants.AsNoTracking() on user.TenantId equals tenant.Id
                      where user.PublicId == request.Id && user.Role == UserRole.ComplianceOfficer
                      select new { user, tenant }
                  ).SingleOrDefaultAsync(cancellationToken)
                  ?? throw new NotFoundException("ComplianceOfficer", request.Id);

        return ComplianceOfficerDto.From(row.user, row.tenant);
    }
}
