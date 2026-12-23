using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.AdvisorySchedules;
using MyWealthV2.Application.RiskProfiles;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R12, R35: <c>GET /tenants/{tenantId}/disclosure-statement</c>, the current version.</summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.AdviceRead)]
public record GetDisclosureStatementQuery(Guid TenantId) : IRequest<DisclosureStatementDto>;

public class GetDisclosureStatementQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetDisclosureStatementQuery, DisclosureStatementDto>
{
    public async Task<DisclosureStatementDto> Handle(GetDisclosureStatementQuery request, CancellationToken cancellationToken)
    {
        var tenant = await RiskQuestionnaireReader.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        var versions = await DisclosureReader.StatementVersionsAsync(db, tenant.Id, cancellationToken);
        var current = versions.LastOrDefault();
        var rates = await DisclosureReader.FeeRatesAsync(db, tenant.Id, AdvisoryFeeScheduleRules.Today(time), cancellationToken);
        return new DisclosureStatementDto(
            current?.Number ?? 0,
            current?.WrittenAt,
            current?.ChangeNote,
            DisclosureStatementSectionDto.AllOf(current),
            rates,
            versions.Reverse()
                .Select(version => new DisclosureStatementVersionLineDto(
                    version.Number,
                    version.WrittenAt,
                    version.MaterialChanges().Select(section => section.ToString()).ToList(),
                    version.ChangeNote))
                .ToList());
    }
}

/// <summary>Advice-disclosure R1, R35: <c>GET …/disclosure-statement/versions/{number}</c>.</summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.AdviceRead)]
public record GetDisclosureStatementVersionQuery(Guid TenantId, int Number) : IRequest<DisclosureStatementVersionDto>;

public class GetDisclosureStatementVersionQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDisclosureStatementVersionQuery, DisclosureStatementVersionDto>
{
    public async Task<DisclosureStatementVersionDto> Handle(
        GetDisclosureStatementVersionQuery request, CancellationToken cancellationToken)
    {
        var tenant = await RiskQuestionnaireReader.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        var version = await db.DisclosureStatementVersions.IgnoreQueryFilters().AsNoTracking()
                .Include(row => row.Sections)
                .SingleOrDefaultAsync(row => row.TenantId == tenant.Id && row.Number == request.Number, cancellationToken)
            ?? throw new NotFoundException("Disclosure statement version", request.Number);
        return new DisclosureStatementVersionDto(
            version.Number, version.WrittenAt, version.ChangeNote, DisclosureStatementSectionDto.AllOf(version));
    }
}
