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

public class GetComplianceOfficersQueryHandler
    : IRequestHandler<GetComplianceOfficersQuery, PagedList<ComplianceOfficerDto>>
{
    public Task<PagedList<ComplianceOfficerDto>> Handle(
        GetComplianceOfficersQuery request,
        CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}

[Authorize(Policy = Policies.ComplianceOfficersManage)]
public record GetComplianceOfficerByIdQuery(Guid Id) : IRequest<ComplianceOfficerDto>;

public class GetComplianceOfficerByIdQueryHandler
    : IRequestHandler<GetComplianceOfficerByIdQuery, ComplianceOfficerDto>
{
    public Task<ComplianceOfficerDto> Handle(GetComplianceOfficerByIdQuery request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
